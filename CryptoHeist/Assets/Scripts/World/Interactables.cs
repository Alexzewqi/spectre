using System.Collections.Generic;
using UnityEngine;

namespace CryptoHeist
{
    /// <summary>Street ATM. Robbers hack it for a payout; cops hack it to lock it down.</summary>
    public class Atm : MonoBehaviour, IHackable
    {
        public float readyAt;
        Renderer screen;
        bool shownReady = true;
        int id;

        public bool Ready { get { return Time.time >= readyAt; } }
        public Vector3 StandPos { get { return transform.position + transform.forward * 1.8f; } }

        public static Atm Create(Transform parent, Vector3 pos, float yaw, int id)
        {
            var t = Art.Empty("ATM " + id, parent, pos);
            t.localRotation = Quaternion.Euler(0, yaw, 0);
            var a = t.gameObject.AddComponent<Atm>();
            a.id = id;
            Art.Box(t, new Vector3(0, 1f, 0), new Vector3(1f, 2f, 0.8f), Art.Lit(new Color(0.16f, 0.17f, 0.2f)));
            a.screen = Art.Box(t, new Vector3(0, 1.35f, 0.41f), new Vector3(0.7f, 0.5f, 0.03f), Art.Unlit(World.HackColor), false).GetComponent<Renderer>();
            Art.Box(t, new Vector3(0, 2.1f, 0), new Vector3(1.1f, 0.25f, 0.9f), Art.Unlit(World.CoinColor), false);
            Art.Box(t, new Vector3(0, 0.95f, 0.45f), new Vector3(0.6f, 0.06f, 0.12f), Art.Lit(new Color(0.4f, 0.4f, 0.42f)), false);
            return a;
        }

        void OnEnable() { World.Hackables.Add(this); }
        void OnDisable() { World.Hackables.Remove(this); }

        void Update()
        {
            if (Ready != shownReady)
            {
                shownReady = Ready;
                screen.sharedMaterial = Art.Unlit(shownReady ? World.HackColor : new Color(0.5f, 0.08f, 0.08f));
            }
        }

        public string HackName { get { return "Crypto ATM #" + id; } }
        public int HackDifficulty { get { return 4; } }
        public Vector3 HackPoint { get { return transform.position + Vector3.up * 1.35f + transform.forward * 0.45f; } }
        public bool CanHack(Actor hacker) { return Ready; }

        public void OnHacked(Actor hacker)
        {
            if (!Ready) return;
            if (hacker.team == Team.Robbers)
            {
                Economy.Pay(hacker, Random.Range(4f, 8f), "ATM jackpotted", "ATM-" + id);
                if (Random.value < 0.6f) hacker.AddWanted(1);
                hacker.revealTimer = Mathf.Max(hacker.revealTimer, 8f);
                if (Raids.I != null) Raids.I.AddHeat(10f);
                readyAt = Time.time + 70f;
            }
            else
            {
                Economy.Pay(hacker, 1.5f, "ATM secured", "CITY");
                readyAt = Time.time + 55f;
            }
            hacker.hacks++;
            Sfx.Play("hack", transform.position, 0.8f);
        }
    }

    /// <summary>The vault door. A robber breaching it starts the heist raid.</summary>
    public class VaultDoor : MonoBehaviour, IHackable
    {
        public bool open;
        List<Vector2Int> cells;
        Transform slab;
        float height;

        public Vector3 StandPos { get { return transform.position + Vector3.back * 3f; } }

        public static VaultDoor Create(Transform parent, Vector3 pos, float h, List<Vector2Int> cells)
        {
            var t = Art.Empty("VaultDoor", parent, pos);
            var v = t.gameObject.AddComponent<VaultDoor>();
            v.cells = cells;
            v.height = h;
            v.slab = Art.Box(t, new Vector3(0, h / 2f, 0), new Vector3(cells.Count * City.Cell, h, 0.7f), Art.Lit(new Color(0.45f, 0.47f, 0.52f))).transform;
            var wheel = Art.Cyl(v.slab, new Vector3(0, 0, -0.6f), new Vector3(0.35f, 0.6f, 0.35f), Art.Lit(World.CoinColor));
            wheel.transform.localRotation = Quaternion.Euler(90, 0, 0);
            return v;
        }

        void OnEnable() { World.Hackables.Add(this); }
        void OnDisable() { World.Hackables.Remove(this); }

        void Update()
        {
            float target = open ? height + height / 2f - 0.3f : height / 2f;
            Vector3 p = slab.localPosition;
            p.y = Mathf.MoveTowards(p.y, target, Time.deltaTime * 2.5f);
            slab.localPosition = p;
        }

        public void SetOpen(bool on)
        {
            open = on;
            foreach (var c in cells) City.I.blocked[c.x, c.y] = !on;
        }

        public string HackName { get { return "VAULT DOOR"; } }
        public int HackDifficulty { get { return 6; } }
        public Vector3 HackPoint { get { return transform.position + Vector3.up * 1.6f + Vector3.back * 0.5f; } }
        public bool CanHack(Actor hacker) { return hacker.team == Team.Robbers && Raids.I != null && Raids.I.heist == Raids.HeistState.Ready; }
        public void OnHacked(Actor hacker)
        {
            if (!CanHack(hacker)) return;
            hacker.hacks++;
            Raids.I.StartHeist(hacker);
        }
    }

    /// <summary>A cold-storage hardware wallet from the vault. Robbers carry it to the hideout; cops recover it.</summary>
    public class Loot : MonoBehaviour
    {
        public enum S { InVault, Carried, Dropped, Done }
        public static readonly List<Loot> All = new List<Loot>();

        public S state;
        public float value;
        public Actor carrier;
        Vector3 home;
        GameObject visual;

        public static Loot Create(Transform parent, Vector3 pos)
        {
            var t = Art.Empty("ColdWallet", parent, pos);
            var l = t.gameObject.AddComponent<Loot>();
            l.home = pos;
            l.visual = Art.Box(t, Vector3.zero, new Vector3(0.45f, 0.28f, 0.6f), Art.Lit(World.CoinColor), false);
            Art.Box(l.visual.transform, new Vector3(0, 0.55f, 0), new Vector3(0.7f, 0.2f, 0.5f), Art.Unlit(World.HackColor), false);
            l.Restock();
            return l;
        }

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public void Restock()
        {
            state = S.InVault;
            carrier = null;
            value = Random.Range(15f, 30f);
            transform.position = home;
            visual.SetActive(true);
        }

        public static void DropAll(Actor a)
        {
            for (int i = a.carried.Count - 1; i >= 0; i--)
            {
                var l = a.carried[i];
                l.state = S.Dropped;
                l.carrier = null;
                Vector3 p = a.transform.position + new Vector3(Random.Range(-1f, 1f), 0.5f, Random.Range(-1f, 1f));
                l.transform.position = p;
            }
            a.carried.Clear();
        }

        void PickUp(Actor a)
        {
            state = S.Carried;
            carrier = a;
            a.carried.Add(this);
            a.revealTimer = Mathf.Max(a.revealTimer, 6f);
            if (a.isPlayer) { HUD.Toast("Cold wallet grabbed (" + value.ToString("0.0") + " SPC) - get it to the hideout!", World.CoinColor); Sfx.Play2D("coin"); }
        }

        void Update()
        {
            if (state == S.Done) return;
            var raids = Raids.I;
            if (state == S.Carried)
            {
                if (carrier == null || carrier.dead) { state = S.Dropped; carrier = null; return; }
                transform.position = carrier.transform.position + Vector3.up * 2.3f;
                if ((carrier.transform.position - City.I.depositPoint).sqrMagnitude < 25f)
                {
                    carrier.carried.Remove(this);
                    Economy.Pay(carrier, value, "Cold wallet fenced", "VAULT");
                    carrier.AddWanted(1);
                    if (raids != null) raids.AddHeat(5f);
                    HUD.Feed(carrier.displayName + " fenced a cold wallet (" + value.ToString("0.0") + " SPC)", World.RobberColor);
                    Finish();
                }
                return;
            }

            transform.Rotate(0, 90f * Time.deltaTime, 0);
            bool grabbable = state == S.Dropped || (raids != null && raids.heist == Raids.HeistState.Active && City.I.vaultDoor.open);
            var actors = World.Actors;
            for (int i = 0; i < actors.Count; i++)
            {
                var a = actors[i];
                if (a.dead || a.vehicle != null) continue;
                Vector3 d = a.transform.position - transform.position;
                d.y = 0;
                if (d.sqrMagnitude > 3.2f) continue;
                if (a.team == Team.Robbers)
                {
                    if (grabbable && a.carried.Count < 2) { PickUp(a); return; }
                }
                else if (state == S.Dropped)
                {
                    Economy.Pay(a, value * 0.4f, "Cold wallet recovered", "VAULT");
                    HUD.Feed(a.displayName + " recovered a cold wallet", World.CopColor);
                    Finish();
                    return;
                }
            }
        }

        void Finish()
        {
            state = S.Done;
            carrier = null;
            visual.SetActive(false);
        }
    }

    /// <summary>GPU rig in the hideout. Mines SPC for the robbers until the cops seize it.</summary>
    public class MiningRig : MonoBehaviour, IHackable, IInteractable
    {
        public bool active = true;
        Renderer led;
        Transform fan;
        float timer;
        int id;

        public static MiningRig Create(Transform parent, Vector3 pos, int id)
        {
            var t = Art.Empty("Rig " + id, parent, pos);
            var r = t.gameObject.AddComponent<MiningRig>();
            r.id = id;
            Art.Box(t, new Vector3(0, 0.75f, 0), new Vector3(1.4f, 1.5f, 1.1f), Art.Lit(new Color(0.14f, 0.15f, 0.18f)));
            for (int i = 0; i < 3; i++)
                Art.Box(t, new Vector3(-0.4f + i * 0.4f, 1.0f, -0.56f), new Vector3(0.3f, 0.7f, 0.04f), Art.Lit(new Color(0.25f, 0.3f, 0.35f)), false);
            r.fan = Art.Box(t, new Vector3(0, 0.4f, -0.58f), new Vector3(0.5f, 0.08f, 0.03f), Art.Lit(new Color(0.6f, 0.6f, 0.65f)), false).transform;
            r.led = Art.Box(t, new Vector3(0, 1.56f, 0), new Vector3(1.2f, 0.08f, 0.9f), Art.Unlit(Color.green), false).GetComponent<Renderer>();
            r.timer = id * 0.5f;
            return r;
        }

        void OnEnable() { World.Hackables.Add(this); World.Interactables.Add(this); }
        void OnDisable() { World.Hackables.Remove(this); World.Interactables.Remove(this); }

        void Update()
        {
            if (!active || GameManager.I == null || !GameManager.I.Playing) return;
            fan.Rotate(0, 0, 720f * Time.deltaTime);
            timer += Time.deltaTime;
            if (timer >= 5f)
            {
                timer = 0;
                Economy.TeamIncome(Team.Robbers, 0.15f, "Block reward", "RIG-" + id.ToString("00"));
            }
        }

        bool RaidOn { get { return Raids.I != null && Raids.I.hideoutRaid; } }

        public void Seize(Actor cop)
        {
            if (!active) return;
            active = false;
            led.sharedMaterial = Art.Unlit(Color.red);
            Economy.Pay(cop, 6f, "Mining rig seized", "RIG-" + id.ToString("00"));
            HUD.Feed(cop.displayName + " seized mining rig " + id, World.CopColor);
            Sfx.Play("hack", transform.position, 0.7f);
        }

        public void Repair(Actor robber)
        {
            if (active) return;
            active = true;
            led.sharedMaterial = Art.Unlit(Color.green);
            Economy.Pay(robber, 1f, "Rig back online", "RIG-" + id.ToString("00"));
            Sfx.Play("beep", transform.position, 0.7f);
        }

        // Hack: cops can seize remotely during a raid.
        public string HackName { get { return "Mining rig " + id; } }
        public int HackDifficulty { get { return 3; } }
        public Vector3 HackPoint { get { return transform.position + Vector3.up * 1.3f; } }
        public bool CanHack(Actor hacker) { return hacker.team == Team.Cops ? (active && RaidOn) : (!active && !RaidOn); }
        public void OnHacked(Actor hacker)
        {
            hacker.hacks++;
            if (hacker.team == Team.Cops) Seize(hacker); else Repair(hacker);
        }

        public Vector3 InteractPoint { get { return transform.position + Vector3.up; } }
        public float InteractRange { get { return 3f; } }
        public float HoldTime { get { return 2.5f; } }
        public string Prompt(Actor a)
        {
            if (a.team == Team.Cops) return active && RaidOn ? "Hold E - seize mining rig" : null;
            return !active && !RaidOn ? "Hold E - bring rig back online" : null;
        }
        public void Interact(Actor a) { if (a.team == Team.Cops) Seize(a); else Repair(a); }
    }

    /// <summary>The hideout's stash server. Cops who breach it mid-raid seize a cut of the robbers' whole score.</summary>
    public class StashServer : MonoBehaviour, IHackable
    {
        public static StashServer Create(Transform parent, Vector3 pos)
        {
            var t = Art.Empty("StashServer", parent, pos);
            var s = t.gameObject.AddComponent<StashServer>();
            Art.Box(t, new Vector3(0, 1.2f, 0), new Vector3(1.3f, 2.4f, 1.3f), Art.Lit(new Color(0.1f, 0.1f, 0.12f)));
            for (int i = 0; i < 5; i++)
                Art.Box(t, new Vector3(-0.66f, 0.5f + i * 0.4f, 0), new Vector3(0.03f, 0.12f, 1f), Art.Unlit(i % 2 == 0 ? World.HackColor : World.RobberColor), false);
            return s;
        }

        void OnEnable() { World.Hackables.Add(this); }
        void OnDisable() { World.Hackables.Remove(this); }

        public string HackName { get { return "STASH SERVER"; } }
        public int HackDifficulty { get { return 7; } }
        public Vector3 HackPoint { get { return transform.position + Vector3.up * 1.4f + Vector3.left * 0.7f; } }
        public bool CanHack(Actor hacker)
        {
            return hacker.team == Team.Cops && Raids.I != null && Raids.I.hideoutRaid && !Raids.I.stashHacked;
        }
        public void OnHacked(Actor hacker)
        {
            if (!CanHack(hacker)) return;
            Raids.I.stashHacked = true;
            float amt = Mathf.Max(0, Economy.TeamScore[(int)Team.Robbers] * 0.15f);
            Economy.TeamScore[(int)Team.Robbers] -= amt;
            Economy.Pay(hacker, amt, "Robber stash seized", "HIDEOUT-STASH");
            hacker.hacks++;
            HUD.Banner("STASH SEIZED: cops took " + amt.ToString("0") + " " + Economy.Coin, World.CopColor);
            Economy.Shock(-0.1f, "Police seize robber stash - SPC wobbles");
            Sfx.Play("hack", transform.position, 1f);
        }
    }

    /// <summary>Shop kiosk in each base (the shop also opens anywhere with B).</summary>
    public class ShopTerminal : MonoBehaviour, IInteractable
    {
        string label;
        public static ShopTerminal Create(Transform parent, Vector3 pos, string label)
        {
            var t = Art.Empty(label, parent, pos);
            var s = t.gameObject.AddComponent<ShopTerminal>();
            s.label = label;
            Art.Box(t, new Vector3(0, 0.6f, 0), new Vector3(1.2f, 1.2f, 0.9f), Art.Lit(new Color(0.18f, 0.18f, 0.2f)));
            var scr = Art.Box(t, new Vector3(0, 1.55f, 0), new Vector3(1.1f, 0.7f, 0.08f), Art.Unlit(World.HackColor), false);
            scr.transform.localRotation = Quaternion.Euler(-12, 0, 0);
            return s;
        }
        void OnEnable() { World.Interactables.Add(this); }
        void OnDisable() { World.Interactables.Remove(this); }
        public Vector3 InteractPoint { get { return transform.position + Vector3.up; } }
        public float InteractRange { get { return 3.2f; } }
        public float HoldTime { get { return 0f; } }
        public string Prompt(Actor a) { return "E - " + label; }
        public void Interact(Actor a) { if (a.isPlayer) HUD.shopOpen = true; }
    }

    /// <summary>Automated gun. Vault turrets wake during a heist, hideout turrets during a police raid. Hackable to flip sides.</summary>
    public class Turret : MonoBehaviour, IDamageable, IHackable
    {
        public Team team;
        public float hp = 180f;
        float hackedTimer, disabledTimer, scanTimer, fireTimer;
        Transform head;
        Renderer led;
        Actor target;
        string label;
        Team shownTeam;
        bool shownOn;

        public static Turret Create(Transform parent, Vector3 pos, Team team, string label)
        {
            var t = Art.Empty(label, parent, pos);
            var tu = t.gameObject.AddComponent<Turret>();
            tu.team = team;
            tu.label = label;
            Art.Box(t, new Vector3(0, 0.6f, 0), new Vector3(0.9f, 1.2f, 0.9f), Art.Lit(new Color(0.2f, 0.2f, 0.23f)));
            tu.head = Art.Empty("Head", t, new Vector3(0, 1.55f, 0));
            Art.Box(tu.head, Vector3.zero, new Vector3(0.7f, 0.5f, 0.8f), Art.Lit(new Color(0.3f, 0.3f, 0.34f)));
            var barrel = Art.Cyl(tu.head, new Vector3(0, 0, 0.7f), new Vector3(0.12f, 0.4f, 0.12f), Art.Lit(new Color(0.1f, 0.1f, 0.1f)));
            barrel.transform.localRotation = Quaternion.Euler(90, 0, 0);
            tu.led = Art.Box(tu.head, new Vector3(0, 0.3f, 0), new Vector3(0.3f, 0.1f, 0.3f), Art.Unlit(Color.gray), false).GetComponent<Renderer>();
            return tu;
        }

        void OnEnable() { World.Hackables.Add(this); }
        void OnDisable() { World.Hackables.Remove(this); }

        Team Side { get { return hackedTimer > 0 ? World.Other(team) : team; } }

        public bool Online
        {
            get
            {
                if (disabledTimer > 0 || Raids.I == null) return false;
                return team == Team.Cops ? Raids.I.heist == Raids.HeistState.Active : Raids.I.hideoutRaid;
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (hackedTimer > 0) hackedTimer -= dt;
            if (disabledTimer > 0) { disabledTimer -= dt; if (disabledTimer <= 0) hp = 180f; }
            bool on = Online;
            if (on != shownOn || Side != shownTeam)
            {
                shownOn = on;
                shownTeam = Side;
                led.sharedMaterial = Art.Unlit(on ? World.TeamColor(Side) : Color.gray);
            }
            if (!on) { target = null; return; }

            scanTimer -= dt;
            if (scanTimer <= 0)
            {
                scanTimer = 0.3f;
                target = null;
                float best = 28f * 28f;
                foreach (var a in World.Actors)
                {
                    if (a.dead || a.team == Side || a.invulnTimer > 0) continue;
                    float d = (a.Chest - head.position).sqrMagnitude;
                    if (d < best && Combat.HasLOS(head.position, a.Chest, transform, a.HitRoot)) { best = d; target = a; }
                }
            }
            if (target == null) { head.Rotate(0, 40f * dt, 0); return; }

            Vector3 to = target.Chest - head.position;
            head.rotation = Quaternion.RotateTowards(head.rotation, Quaternion.LookRotation(to), 220f * dt);
            fireTimer -= dt;
            if (fireTimer <= 0 && Vector3.Angle(head.forward, to) < 12f)
            {
                fireTimer = 0.42f;
                Vector3 dir = Combat.Spread(head.forward, 3.5f);
                Vector3 from = head.position + head.forward * 0.9f;
                Vector3 end = from + dir * 40f;
                RaycastHit hit;
                if (Combat.Raycast(from, dir, 40f, transform, out hit))
                {
                    end = hit.point;
                    var d = hit.collider.GetComponentInParent<IDamageable>();
                    var victim = d as Actor;
                    if (d != null && !(d is Turret) && (victim == null || victim.team != Side)) d.TakeDamage(8f, null, hit.point);
                }
                Combat.Tracer(from, end, World.TeamColor(Side));
                Sfx.Play("smg", from, 0.3f);
            }
        }

        public void TakeDamage(float amount, Actor attacker, Vector3 point)
        {
            if (disabledTimer > 0 || !Online) return;
            hp -= amount;
            if (hp <= 0)
            {
                disabledTimer = 60f;
                Combat.Explosion(transform.position + Vector3.up * 1.5f, 2.5f, 0f, attacker);
                if (attacker != null) Economy.Pay(attacker, 2f, "Turret destroyed");
            }
        }

        public string HackName { get { return label; } }
        public int HackDifficulty { get { return 4; } }
        public Vector3 HackPoint { get { return head.position; } }
        public bool CanHack(Actor hacker) { return Online && hacker.team != Side; }
        public void OnHacked(Actor hacker)
        {
            // Flip to the hacker's side for a while (or flip back if it was already turned).
            hackedTimer = hacker.team == team ? 0f : 40f;
            hacker.hacks++;
            HUD.Feed(hacker.displayName + " hijacked a turret", World.HackColor);
            Sfx.Play("hack", transform.position, 0.8f);
        }
    }

    /// <summary>Air-dropped crate with a random-rarity weapon, shield, materials and SPC.</summary>
    public class SupplyCrate : MonoBehaviour, IInteractable
    {
        public bool landed, opened;
        Transform chute;

        public static SupplyCrate Spawn(Vector3 ground)
        {
            var t = Art.Empty("SupplyDrop", World.Root, ground + Vector3.up * 70f);
            var c = t.gameObject.AddComponent<SupplyCrate>();
            Art.Box(t, new Vector3(0, 0.6f, 0), new Vector3(1.6f, 1.2f, 1.6f), Art.Lit(new Color(0.15f, 0.35f, 0.7f)));
            Art.Box(t, new Vector3(0, 0.6f, 0), new Vector3(1.65f, 0.25f, 1.65f), Art.Unlit(World.CoinColor), false);
            c.chute = Art.Ball(t, new Vector3(0, 4.5f, 0), new Vector3(4.5f, 3f, 4.5f), Art.Lit(new Color(0.9f, 0.9f, 0.95f))).transform;
            Art.Box(t, new Vector3(0, 40f, 0), new Vector3(0.5f, 80f, 0.5f), Art.Unlit(new Color(0.3f, 0.7f, 1f, 0.3f)), false);
            return c;
        }

        void OnEnable() { World.Interactables.Add(this); }
        void OnDisable() { World.Interactables.Remove(this); }

        void Update()
        {
            if (landed) return;
            Vector3 p = transform.position;
            p.y = Mathf.MoveTowards(p.y, 0.1f, 9f * Time.deltaTime);
            transform.position = p;
            if (p.y <= 0.11f)
            {
                landed = true;
                if (chute != null) Destroy(chute.gameObject);
                Sfx.Play("build", p, 1f);
            }
        }

        public Vector3 InteractPoint { get { return transform.position + Vector3.up * 0.6f; } }
        public float InteractRange { get { return 3.2f; } }
        public float HoldTime { get { return 1f; } }
        public string Prompt(Actor a) { return landed && !opened ? "Hold E - open supply drop" : null; }

        public void Interact(Actor a)
        {
            if (!landed || opened) return;
            opened = true;
            float r = Random.value;
            int rarity = r < 0.45f ? 1 : (r < 0.82f ? 2 : 3);
            var def = Weapons.Lootable[Random.Range(0, Weapons.Lootable.Length)];
            a.GiveWeapon(def, rarity);
            a.shield = Mathf.Min(100f, a.shield + 50f);
            a.mats += 10;
            a.medkits++;
            Economy.Pay(a, Random.Range(5f, 12f), "Supply drop paper wallet", "AIRDROP");
            HUD.Feed(a.displayName + " looted the supply drop: " + Weapons.RarityNames[rarity] + " " + def.name, Weapons.RarityColors[rarity]);
            if (a.isPlayer) HUD.Toast("Got " + Weapons.RarityNames[rarity] + " " + def.name + ", +50 shield, +10 mats, medkit", Weapons.RarityColors[rarity]);
            a.RefreshGunModel();
            Destroy(gameObject);
        }
    }

    /// <summary>SPC spilled by a downed player. First one to walk over it keeps it.</summary>
    public class WalletDrop : MonoBehaviour
    {
        public float amount;
        float life = 45f;
        string owner;

        public static void Spawn(Vector3 pos, float amount, string owner)
        {
            var t = Art.Empty("WalletDrop", World.Root, pos);
            var w = t.gameObject.AddComponent<WalletDrop>();
            w.amount = amount;
            w.owner = owner;
            Art.Cyl(t, Vector3.zero, new Vector3(0.5f, 0.05f, 0.5f), Art.Unlit(World.CoinColor)).transform.localRotation = Quaternion.Euler(90, 0, 0);
        }

        void OnEnable() { World.Drops.Add(this); }
        void OnDisable() { World.Drops.Remove(this); }

        void Update()
        {
            transform.Rotate(0, 180f * Time.deltaTime, 0);
            life -= Time.deltaTime;
            if (life <= 0) { Destroy(gameObject); return; }
            foreach (var a in World.Actors)
            {
                if (a.dead) continue;
                Vector3 d = a.transform.position - transform.position;
                d.y = 0;
                if (d.sqrMagnitude < 2.6f)
                {
                    Economy.Pay(a, amount, "Looted wallet of " + owner, owner);
                    Destroy(gameObject);
                    return;
                }
            }
        }
    }

    /// <summary>Player-built cover: a wall or a ramp.</summary>
    public class BuildPiece : MonoBehaviour, IDamageable
    {
        public float hp = 150f;
        public Team team;

        public static GameObject MakeVisual(Transform parent, int kind, Material mat, bool collider)
        {
            var t = Art.Empty("Build", parent, Vector3.zero);
            if (kind == 0) Art.Box(t, new Vector3(0, 1.5f, 0), new Vector3(4f, 3f, 0.3f), mat, collider);
            else
            {
                var ramp = Art.Box(t, new Vector3(0, 1.45f, 0), new Vector3(3.8f, 0.3f, 5.1f), mat, collider);
                ramp.transform.localRotation = Quaternion.Euler(-35f, 0, 0);
            }
            return t.gameObject;
        }

        public static void Place(Vector3 pos, float yaw, int kind, Actor by)
        {
            Color c = by.team == Team.Cops ? new Color(0.35f, 0.45f, 0.62f) : new Color(0.55f, 0.36f, 0.25f);
            var g = MakeVisual(World.Root, kind, Art.Lit(c), true);
            g.transform.position = pos;
            g.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var b = g.AddComponent<BuildPiece>();
            b.team = by.team;
            Sfx.Play("build", pos, 0.9f);
        }

        public void TakeDamage(float amount, Actor attacker, Vector3 point)
        {
            hp -= amount;
            if (hp <= 0)
            {
                Combat.Spark(transform.position + Vector3.up * 1.5f, new Color(0.8f, 0.7f, 0.5f), 1.5f, 0.15f);
                Destroy(gameObject);
            }
        }
    }
}
