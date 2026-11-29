
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;

namespace AutoCombatHK
{
    [BepInPlugin("com.autocombat.hk", "AutoCombat", "1.0.4")]
    public class AutoCombatPlugin : BaseUnityPlugin
    {
        private ConfigEntry<bool> modEnabled, debugEnabled;
        private ConfigEntry<string> ignoreEnemies;
        private const float BASE_REACH = 3.5f;

        // GameObject.name in-game is the display name, not the wiki internal code.
        // These are the names seen in BepInEx logs; suffixes like (1)/(7) are handled.
        private const string DEFAULT_IGNORE =
            "Acid Flyer,Crystal Crawler,Crystallised Lazer Bug,Mines Crawler,Garpede,Durandoo," +
            "Ooma,Uoma,Jelly Crawler,Jellyfish,Charged Lumafly,Goam,Revek,Wingmould,Void Tendrils";
        private const string LEGACY_IGNORE =
            "ACID_FLYER,CRYS_LAZER_BUG,BIG_CENTIPEDE,ACID_WALKER,JELLYFISH,JELLY_CRAWLER," +
            "CHARGED_LUMAFLY,GOAM,REVEK,WINGMOULD,VOID_TENDRILS";
        private readonly List<string> ignoredNames = new List<string>();
        private string ignoreSource;
        private bool loggedCrash;

        private static readonly Type HeroType = Type.GetType("HeroController, Assembly-CSharp");
        private static readonly Type EnemyType = Type.GetType("HealthManager, Assembly-CSharp");
        private static readonly Type DirType = Type.GetType("GlobalEnums.AttackDirection, Assembly-CSharp");
        private static readonly Type PlayerDataType = Type.GetType("PlayerData, Assembly-CSharp");

        private static FieldInfo fInstance, fState, fHeroDead, fEnemyDead, fHp, fFacing, fAttacking,
            fUpAttacking, fDownAttacking, fBouncing, fTransitioning, fPlayerData, fCharm13, fCharm17, fCharm18, fCharms;
        private static MethodInfo mAttack, mCanAttack, mGetDead, mFindObjects, mFindAllObjects;
        private static object dirSide, dirUp, dirDown;

        private bool ready, lastKey;
        private float cooldown;
        private const int DEBUG_INTERVAL_FRAMES = 120;
        private int debugFrame;

        private void Awake()
        {
            modEnabled = Config.Bind("General", "Enabled", true, "Master switch (F8)");
            debugEnabled = Config.Bind("General", "Debug", false, "Log detected targets and attack decisions");
            ignoreEnemies = Config.Bind("General", "IgnoreEnemies", DEFAULT_IGNORE,
                "Comma-separated enemy names to never attack; partial names work, case/spacing ignored");
            if (ignoreEnemies.Value == LEGACY_IGNORE)
                ignoreEnemies.Value = DEFAULT_IGNORE;
            Init();
        }

        private bool Init()
        {
            if (ready) return true;
            if (HeroType == null || EnemyType == null) return false;

            fInstance = HeroType.GetField("_instance", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            fState = HeroType.GetField("cState", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            fPlayerData = HeroType.GetField("playerData", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            mAttack = HeroType.GetMethod("Attack", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            mCanAttack = HeroType.GetMethod("CanAttack", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

            Type s = fState != null ? fState.FieldType : null;
            if (s != null)
            {
                fFacing = s.GetField("facingRight");
                fAttacking = s.GetField("attacking");
                fUpAttacking = s.GetField("upAttacking");
                fDownAttacking = s.GetField("downAttacking");
                fBouncing = s.GetField("bouncing");
                fTransitioning = s.GetField("transitioning");
                fHeroDead = s.GetField("dead");
            }
            fEnemyDead = EnemyType.GetField("isDead", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            fHp = EnemyType.GetField("hp", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            mGetDead = EnemyType.GetMethod("GetIsDead", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            mFindObjects = typeof(UnityEngine.Object).GetMethod("FindObjectsOfType", new[] { typeof(Type) });
            mFindAllObjects = typeof(UnityEngine.Resources).GetMethod("FindObjectsOfTypeAll", new[] { typeof(Type) });

            if (PlayerDataType != null)
            {
                fCharm13 = PlayerDataType.GetField("equippedCharm_13", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                fCharm17 = PlayerDataType.GetField("equippedCharm_17", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                fCharm18 = PlayerDataType.GetField("equippedCharm_18", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                fCharms = PlayerDataType.GetField("equippedCharms", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            }
            if (DirType != null)
            {
                dirSide = Enum.Parse(DirType, "normal");
                dirUp = Enum.Parse(DirType, "upward");
                dirDown = Enum.Parse(DirType, "downward");
            }
            ready = fInstance != null && mAttack != null && fState != null && dirSide != null;
            return ready;
        }

        private bool HasCharm(object pd, FieldInfo field, int[] ids)
        {
            if (field != null && (bool)field.GetValue(pd)) return true;
            if (fCharms != null)
            {
                object list = fCharms.GetValue(pd);
                if (list is IList items)
                    foreach (object o in items)
                        if (o != null)
                            foreach (int id in ids)
                                if (Convert.ToInt32(o) == id) return true;
            }
            return false;
        }

        private float GetReach(object hero)
        {
            bool mop = false, ln = false;
            try
            {
                object pd = fPlayerData != null ? fPlayerData.GetValue(hero) : null;
                if (pd != null)
                {
                    mop = HasCharm(pd, fCharm13, new[] { 13 });
                    ln = HasCharm(pd, fCharm17, new[] { 17, 18 }) || HasCharm(pd, fCharm18, new[] { 17, 18 });
                }
            }
            catch { }
            float mult = mop && ln ? 1.4f : mop ? 1.25f : ln ? 1.15f : 1f;
            return BASE_REACH * mult;
        }

        private void Update()
        {
            try { Tick(); }
            catch (Exception e)
            {
                // A destroyed-object error repeats every frame; log it once, not forever.
                if (!loggedCrash) { Logger.LogWarning("AutoCombat: " + e.Message); loggedCrash = true; }
            }
        }
        private void Tick()

        {
            bool key = Input.GetKey(KeyCode.F8);
            if (key && !lastKey) modEnabled.Value = !modEnabled.Value;
            lastKey = key;

            if (!modEnabled.Value || !Init()) return;
            object hero = fInstance.GetValue(null);
            // After a scene change the cached Unity object can be destroyed while still
            // non-null to C#; touching its transform then throws every frame.
            if (hero == null || (UnityEngine.Object)(Component)hero == null) return;
            object state = fState.GetValue(hero);
            if (state == null || Bool(fHeroDead, state) || Bool(fTransitioning, state)) return;

            cooldown -= Time.deltaTime;
            if (cooldown > 0f) return;
            if (Bool(fAttacking, state) || Bool(fUpAttacking, state) || Bool(fDownAttacking, state) || Bool(fBouncing, state)) return;
            if (mCanAttack != null && !(bool)mCanAttack.Invoke(hero, null)) return;

            Vector3 pos = ((Component)hero).transform.position;
            bool facing = Bool(fFacing, state);
            float r = GetReach(hero);
            Component target = null;
            object dir = null;
            float best = float.MaxValue;

            if (mFindObjects == null) return;
            DebugEnemies(pos, r);
            Array enemies = (Array)mFindObjects.Invoke(null, new object[] { EnemyType });
            foreach (object e in enemies)
            {
                if (e == null || IsDead(e)) continue;
                if (Num(fHp, e) <= 0f) continue;
                // Trial scenes keep dormant pre-spawned enemies whose HealthManager stays active
                // with hp>0 but whose collider is disabled. They are not hittable; skip them.
                Component ec = (Component)e;
                if (IsIgnored(ec.gameObject)) continue;
                Collider2D ecCol = ec.GetComponent<Collider2D>();
                if (ecCol == null || !ecCol.enabled) continue;
                Vector3 p = ec.transform.position;
                float dx = p.x - pos.x, dy = p.y - pos.y;
                float ax = Math.Abs(dx), ay = Math.Abs(dy);

                if (dy > 0.4f && ay <= r && ax < 1.4f)
                {
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < best) { best = d; target = (Component)e; dir = dirUp; }
                }
                else if (dy < -0.4f && ay <= r && ax < 1.4f)
                {
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < best) { best = d; target = (Component)e; dir = dirDown; }
                }
                else if (ay <= 1.2f && ax <= r && (dx >= 0f) == facing && ax < best)
                {
                    best = ax; target = (Component)e; dir = dirSide;
                }
            }

            if (target == null) return;
            LogAttack(hero, target, dir, best);
            try
            {
                mAttack.Invoke(hero, new object[] { dir });
                cooldown = 0.08f;
            }
            catch { }
        }

        private void LogDebug(string msg)
        {
            if (debugEnabled != null && debugEnabled.Value) Logger.LogInfo("AutoCombat DBG: " + msg);
        }

        private void LogAttack(object hero, Component target, object dir, float d)
        {
            if (debugEnabled == null || !debugEnabled.Value) return;
            GameObject go = target.gameObject;
            Vector3 tp = target.transform.position;
            Vector3 hp = ((Component)hero).transform.position;
            Collider2D col = go.GetComponent<Collider2D>();
            Renderer rend = go.GetComponent<Renderer>();
            bool onScreen = false;
            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 vp = cam.WorldToViewportPoint(tp);
                onScreen = vp.z > 0f && vp.x >= 0f && vp.x <= 1f && vp.y >= 0f && vp.y <= 1f;
            }
            LogDebug(string.Format(
                "ATTACK dir={0} target={1} hp={2} d={3:F2} pos={4:F1},{5:F1} hero={6:F1},{7:F1} col={8} colEnabled={9} rend={10} visible={11} onScreen={12}",
                dir, go.name, Num(fHp, target.gameObject.GetComponent(EnemyType)), d,
                tp.x, tp.y, hp.x, hp.y,
                col != null, col != null && col.enabled,
                rend != null && rend.enabled, rend != null && rend.isVisible, onScreen));
        }

        // FindObjectsOfType skips inactive objects, so in debug mode also dump the
        // dormant HealthManagers that the trial system keeps in cages between waves.
        private void DebugEnemies(Vector3 pos, float r)
        {
            if (debugEnabled == null || !debugEnabled.Value) return;
            if (++debugFrame % DEBUG_INTERVAL_FRAMES != 0) return;
            try
            {
                Array live = (Array)mFindObjects.Invoke(null, new object[] { EnemyType });
                Array all = mFindAllObjects != null
                    ? (Array)mFindAllObjects.Invoke(null, new object[] { EnemyType })
                    : live;
                var seen = new System.Collections.Generic.HashSet<int>();
                int shown = 0;
                foreach (Array arr in new[] { live, all })
                {
                    foreach (object e in arr)
                    {
                        if (e == null || shown >= 8) continue;
                        Component c = (Component)e;
                        if (!seen.Add(c.gameObject.GetInstanceID())) continue;
                        Vector3 p = c.transform.position;
                        float dx = p.x - pos.x, dy = p.y - pos.y;
                        // Only nearby objects matter for targeting; the full object list spans
                        // unloaded scenes and produced tens of thousands of irrelevant lines.
                        if (Math.Abs(dx) > r + 2f || Math.Abs(dy) > r + 2f) continue;
                        LogDebug(string.Format(
                            "enemy name={0} active={1} selfActive={2} hp={3} dead={4} pos={5:F1},{6:F1} d={7:F2},{8:F2} inReach={9} ignored={10}",
                            c.gameObject.name, c.gameObject.activeInHierarchy, c.gameObject.activeSelf,
                            Num(fHp, e), IsDead(e), p.x, p.y, dx, dy,
                            Math.Abs(dx) <= r && Math.Abs(dy) <= r, IsIgnored(c.gameObject)));
                        shown++;
                    }
                }
            }
            catch (Exception e) { LogDebug("scan failed: " + e.Message); }
        }

        // Compare on letters/digits only so "ACID_FLYER" also matches "Acid Flyer(Clone)".
        private static string Normalize(string s)
        {
            if (s == null) return "";
            var buf = new System.Text.StringBuilder(s.Length);
            foreach (char c in s)
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9')) buf.Append(c);
                else if (c >= 'A' && c <= 'Z') buf.Append((char)(c + ('a' - 'A')));
            return buf.ToString();
        }

        private bool IsIgnored(GameObject go)
        {
            if (ignoreEnemies == null) return false;
            string cfg = ignoreEnemies.Value ?? "";
            if (cfg != ignoreSource)
            {
                ignoredNames.Clear();
                foreach (string part in cfg.Split(','))
                {
                    string s = Normalize(part);
                    if (s.Length > 0) ignoredNames.Add(s);
                }
                ignoreSource = cfg;
            }
            string name = Normalize(go.name);
            foreach (string s in ignoredNames)
                if (name.IndexOf(s, StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        private bool IsDead(object e)
        {
            if (Bool(fEnemyDead, e)) return true;
            if (mGetDead == null) return false;
            try { return (bool)mGetDead.Invoke(e, null); } catch { return false; }
        }
        private static bool Bool(FieldInfo f, object o)
        { try { return f != null && o != null && (bool)f.GetValue(o); } catch { return false; } }
        private static float Num(FieldInfo f, object o)
        { try { return f != null && o != null ? Convert.ToSingle(f.GetValue(o)) : 0f; } catch { return 0f; } }
    }
}
