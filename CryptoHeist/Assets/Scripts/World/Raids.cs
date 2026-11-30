using System.Collections.Generic;
using UnityEngine;

namespace CryptoHeist
{
    /// <summary>
    /// Runs the big events:
    ///  - VAULT HEIST   (robbers raid): breach the vault door, haul cold wallets to the hideout.
    ///  - HIDEOUT RAID  (cops raid): once robber heat earns a warrant, seize rigs and the stash server.
    ///  - SUPPLY DROPS  (contested): periodic airdrops with rare weapons.
    /// </summary>
    public class Raids : MonoBehaviour
    {
        public static Raids I;
        public enum HeistState { Ready, Active, Cooldown }

        public HeistState heist = HeistState.Ready;
        public float heistTimer, readySince;
        public readonly List<Loot> loot = new List<Loot>();

        public float warrant;            // 0..100
        public bool hideoutRaid, stashHacked;
        public float raidTimer, raidCooldown;

        public SupplyCrate crate;
        float nextCrate = 50f;

        AudioSource alarm;
        Renderer siren;
        Light sirenLight;

        public void Setup()
        {
            I = this;
            var city = City.I;
            foreach (var p in city.lootSpots) loot.Add(Loot.Create(transform, p));
            readySince = Time.time;

            var g = Art.Empty("Alarm", transform, city.bankCenter + Vector3.up * 7f);
            alarm = g.gameObject.AddComponent<AudioSource>();
            alarm.clip = Sfx.Clip("alarm");
            alarm.loop = true;
            alarm.spatialBlend = 1f;
            alarm.minDistance = 20f;
            alarm.maxDistance = 160f;
            alarm.rolloffMode = AudioRolloffMode.Linear;
            alarm.volume = 0.35f;
            siren = Art.Ball(g, Vector3.zero, Vector3.one * 2f, Art.UnlitUnique(new Color(0.3f, 0, 0))).GetComponent<Renderer>();
            sirenLight = g.gameObject.AddComponent<Light>();
            sirenLight.type = LightType.Point;
            sirenLight.color = Color.red;
            sirenLight.range = 45f;
            sirenLight.intensity = 0f;
        }

        public bool Alarm { get { return heist == HeistState.Active; } }
        /// <summary>Robber bots start a heist on their own if nobody has for a while.</summary>
        public bool BotsShouldHeist { get { return heist == HeistState.Ready && Time.time - readySince > 40f && !hideoutRaid; } }

        public int LootIn(Loot.S state)
        {
            int n = 0;
            foreach (var l in loot) if (l.state == state) n++;
            return n;
        }

        public Loot NearestLoot(Vector3 pos, Loot.S state)
        {
            Loot best = null;
            float bd = float.MaxValue;
            foreach (var l in loot)
            {
                if (l.state != state) continue;
                float d = (l.transform.position - pos).sqrMagnitude;
                if (d < bd) { bd = d; best = l; }
            }
            return best;
        }

        public void AddHeat(float h)
        {
            if (hideoutRaid || raidCooldown > 0) return;
            warrant = Mathf.Min(100f, warrant + h);
        }

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null || !gm.Playing) { if (alarm.isPlaying) alarm.Stop(); return; }
            float dt = Time.deltaTime;

            // Alarm lights and siren follow the heist state on every machine.
            bool ringing = heist == HeistState.Active;
            if (ringing != alarm.isPlaying) { if (ringing) alarm.Play(); else alarm.Stop(); }
            bool flash = ringing && Mathf.Repeat(Time.time * 2f, 1f) < 0.5f;
            siren.sharedMaterial.color = flash ? Color.red : new Color(0.3f, 0, 0);
            sirenLight.intensity = flash ? 3f : 0f;
            if (!Net.Authority) return;

            // ---- heist
            if (heist == HeistState.Active)
            {
                heistTimer -= dt;
                int open = LootIn(Loot.S.InVault) + LootIn(Loot.S.Carried) + LootIn(Loot.S.Dropped);
                if (open == 0) EndHeist("Vault cleaned out");
                else if (heistTimer <= 0) EndHeist("Vault lockdown");
            }
            else if (heist == HeistState.Cooldown)
            {
                heistTimer -= dt;
                if (heistTimer <= 0)
                {
                    heist = HeistState.Ready;
                    readySince = Time.time;
                    foreach (var l in loot) if (l.state == Loot.S.Done || l.state == Loot.S.InVault) l.Restock();
                    HUD.Feed("The crypto vault has been restocked", World.CoinColor);
                }
            }

            // ---- warrant / hideout raid
            if (raidCooldown > 0) raidCooldown -= dt;
            if (!hideoutRaid)
            {
                if (raidCooldown <= 0) warrant = Mathf.Min(100f, warrant + 0.3f * dt);
                if (warrant >= 100f) StartHideoutRaid();
            }
            else
            {
                raidTimer -= dt;
                bool anyRig = false;
                foreach (var r in City.I.rigs) if (r.active) { anyRig = true; break; }
                if (raidTimer <= 0) EndHideoutRaid("Warrant expired");
                else if (!anyRig && stashHacked) EndHideoutRaid("Hideout stripped bare");
            }

            // ---- supply drops
            nextCrate -= dt;
            if (nextCrate <= 0 && crate == null)
            {
                nextCrate = 85f;
                Net.Spawn(Spawner.Crate, City.I.RandomRoadPoint(), 0, Team.Cops, 0, 0, "");
                HUD.Banner("SUPPLY DROP INBOUND", new Color(0.4f, 0.75f, 1f));
                Sfx.Play("drop", City.I.bankCenter + Vector3.up * 30f, 1f);
            }
        }

        public void StartHeist(Actor by)
        {
            if (heist != HeistState.Ready) return;
            heist = HeistState.Active;
            heistTimer = 210f;
            City.I.vaultDoor.SetOpen(true);
            by.AddWanted(2);
            AddHeat(30f);
            Economy.Shock(-0.08f, "ALERT: crypto vault breached - SPC dips");
            HUD.Banner("VAULT BREACHED by " + by.displayName + "!", World.CoinColor);
            HUD.Feed("HEIST: robbers - grab cold wallets, run them to the hideout. Cops - stop them!", World.CoinColor);
            foreach (var a in World.Actors) if (a.team == Team.Robbers) a.AddWanted(1);
        }

        void EndHeist(string reason)
        {
            heist = HeistState.Cooldown;
            heistTimer = 110f;
            City.I.vaultDoor.SetOpen(false);
            HUD.Banner("HEIST OVER - " + reason, World.CoinColor);
            Economy.Shock(0.06f, "Vault secured - markets recover");
        }

        void StartHideoutRaid()
        {
            hideoutRaid = true;
            stashHacked = false;
            raidTimer = 150f;
            HUD.Banner("WARRANT ISSUED - POLICE RAID ON THE HIDEOUT", World.CopColor);
            HUD.Feed("RAID: cops - seize rigs and hack the stash server. Robbers - defend the hideout!", World.CopColor);
        }

        void EndHideoutRaid(string reason)
        {
            hideoutRaid = false;
            warrant = 0;
            raidCooldown = 75f;
            HUD.Banner("RAID OVER - " + reason, World.CopColor);
        }

        /// <summary>One-line objective for the HUD.</summary>
        public string Objective(Team t)
        {
            if (hideoutRaid)
                return t == Team.Cops
                    ? "RAID " + Clock(raidTimer) + " - seize mining rigs (E / hack) and hack the STASH SERVER"
                    : "RAID " + Clock(raidTimer) + " - defend the hideout!";
            if (heist == HeistState.Active)
                return t == Team.Robbers
                    ? "HEIST " + Clock(heistTimer) + " - grab cold wallets (" + LootIn(Loot.S.InVault) + " left) and run them to the hideout"
                    : "HEIST " + Clock(heistTimer) + " - stop the carriers, walk over dropped wallets to recover them";
            if (t == Team.Robbers)
                return heist == HeistState.Ready
                    ? "Rob STORES (pink on the map)  |  hack the VAULT DOOR for a heist  |  skim cops and ATMs  |  mine SPC"
                    : "Rob STORES (pink on the map)  |  vault restocking " + Clock(heistTimer) + "  |  skim cops and ATMs";
            return "Answer store alarms, tase + arrest robbers, skim their wallets  |  warrant " + Mathf.RoundToInt(warrant) + "%";
        }

        public static string Clock(float s)
        {
            int t = Mathf.Max(0, Mathf.CeilToInt(s));
            return (t / 60) + ":" + (t % 60).ToString("00");
        }
    }
}
