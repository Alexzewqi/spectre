using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CryptoHeist
{
    /// <summary>
    /// A cop or robber: the local player, a remote player or a bot. Owns health, shield,
    /// the SPC wallet, weapons, inventory, movement and every status effect.
    /// On clients it is a mirror that is filled in from host snapshots.
    /// </summary>
    public class Actor : MonoBehaviour, IDamageable, IHackable, INetObj
    {
        public Team team;
        public string displayName;
        /// <summary>The player sitting at this machine.</summary>
        public bool isPlayer;
        /// <summary>Host side: the connection driving this actor, if a remote player owns it.</summary>
        public Net.Conn remote;
        /// <summary>Client side: roster says a human (not a bot) owns this actor.</summary>
        public bool remoteHuman;
        public int index;

        public float hp = 100f, shield;
        public float spc;
        public int wanted, mats = 12, medkits = 1, firewall, hackRangeLvl, hackSpeedLvl, skimLvl;
        public int gpus, rigKits, turretKits;
        public readonly List<WeaponInstance> weapons = new List<WeaponInstance>();
        public int cur;

        public CharacterController cc;
        public CharacterModel model;
        public Vehicle vehicle;
        public readonly List<Loot> carried = new List<Loot>();

        public float stunTimer, jamTimer, revealTimer, invulnTimer, firedTimer, hackCooldown;
        public bool dead, jailed;
        public float respawnTimer;
        public int kills, deaths, arrests, hacks;
        public float yaw, pitch;

        // Hacking: who we are linking to (set by our controller) and who is linking to us.
        public int hackTargetId = -1;
        public float hackProgress;
        public Actor hackedBy;
        public float hackedProgress;

        public Actor lastAttacker;
        public float lastHitTime = -99f;
        public Vector3 lastHitFrom;
        public float moveSpeed;

        /// <summary>Bumped whenever the host moves us (respawn, leaving a car) so the owner's client accepts the new position.</summary>
        public byte teleportSeq;

        float vy, selectHold;
        Vector3 lastPos, netPos;
        float netYaw;
        bool netInit;
        int netCarried;
        WeaponDef shownDef;
        int shownRarity = -1;

        public Vector3 EyePos { get { return transform.position + Vector3.up * 1.6f; } }
        public Vector3 Chest { get { return transform.position + Vector3.up * 1.1f; } }
        public Transform HitRoot { get { return vehicle != null ? vehicle.transform : transform; } }
        public WeaponInstance Weapon { get { return weapons.Count > 0 ? weapons[Mathf.Clamp(cur, 0, weapons.Count - 1)] : null; } }
        public float HackRange { get { return 10f + 4f * hackRangeLvl; } }
        /// <summary>Share of a victim's wallet the hacking device skims.</summary>
        public float StealPct { get { return 0.25f + 0.05f * skimLvl; } }
        public bool IsHuman { get { return isPlayer || remote != null || remoteHuman; } }
        public int CarriedCount { get { return Net.IsClient ? netCarried : carried.Count; } }

        public int NetId { get; set; }
        public bool NetSync { get { return true; } }

        void OnEnable() { World.Actors.Add(this); World.Hackables.Add(this); }
        void OnDisable() { World.Actors.Remove(this); World.Hackables.Remove(this); }

        // ------------------------------------------------------------------ personal feedback (works for local and remote humans)

        public void Toast(string text, Color c) { Net.Personal(this, Net.Pm.Toast, text, c); }
        public void Sound2D(string name, float vol = 1f) { Net.Personal(this, Net.Pm.Sound, name, Color.white, vol); }
        public void BannerTo(string text, Color c) { Net.Personal(this, Net.Pm.Banner, text, c); }

        // ------------------------------------------------------------------ frame update

        void Update()
        {
            float dt = Time.deltaTime;
            if (stunTimer > 0) stunTimer -= dt;
            if (jamTimer > 0) jamTimer -= dt;
            if (revealTimer > 0) revealTimer -= dt;
            if (invulnTimer > 0) invulnTimer -= dt;
            if (firedTimer > 0) firedTimer -= dt;
            if (hackCooldown > 0) hackCooldown -= dt;
            if (selectHold > 0) selectHold -= dt;
            if (dead && respawnTimer > 0) respawnTimer -= dt;

            if (!Net.Authority)
            {
                // Mirror: glide remote characters toward their latest snapshot.
                if (!isPlayer && netInit && vehicle == null)
                {
                    float k = 1f - Mathf.Exp(-14f * dt);
                    transform.position = Vector3.Lerp(transform.position, netPos, k);
                    yaw = Mathf.LerpAngle(yaw, netYaw, k);
                    transform.rotation = Quaternion.Euler(0, yaw, 0);
                }
                return;
            }

            if (dead)
            {
                if (respawnTimer <= 0 && GameManager.I != null && GameManager.I.Playing) GameManager.I.Respawn(this);
                return;
            }

            var w = Weapon;
            if (w != null && w.Reloading && Time.time >= w.reloadEnd)
            {
                int need = w.def.mag - w.mag;
                int take = w.def.taser ? need : Mathf.Min(need, w.reserve);
                w.mag += take;
                if (!w.def.taser) w.reserve -= take;
                w.reloadEnd = -1f;
            }

            // Tell a human hacker's victim that a link is building.
            if (IsHuman && hackTargetId >= 0 && hackTargetId < GameManager.Slots)
            {
                var v = GameManager.I != null ? GameManager.I.ActorAt(hackTargetId) : null;
                if (v != null && v.CanHack(this)) { v.hackedBy = this; v.hackedProgress = hackProgress; }
            }
            if (hackedBy != null)
            {
                bool gone = hackedBy.dead || hackedBy.stunTimer > 0 || (hackedBy.IsHuman && hackedBy.hackTargetId != NetId);
                if (gone) { hackedBy = null; hackedProgress = 0; }
            }
        }

        void LateUpdate()
        {
            if (model == null) return;
            Vector3 p = transform.position;
            Vector3 d = p - lastPos;
            d.y = 0;
            lastPos = p;
            float inst = Time.deltaTime > 0 ? d.magnitude / Time.deltaTime : 0;
            moveSpeed = Mathf.Lerp(moveSpeed, inst, 0.25f);
            var w = Weapon;
            if (w != null && (w.def != shownDef || w.rarity != shownRarity))
            {
                shownDef = w.def;
                shownRarity = w.rarity;
                model.SetWeapon(w.def, w.rarity);
            }
            model.Animate(moveSpeed, pitch, stunTimer > 0, dead);
            model.ShowBag(CarriedCount > 0);
        }

        /// <summary>Walk in a world-space direction. Call once per frame, even with zero input, so gravity applies.</summary>
        public void Move(Vector3 wish, bool sprint, bool jump)
        {
            if (dead || vehicle != null || cc == null || !cc.enabled) return;
            wish.y = 0;
            if (wish.sqrMagnitude > 1f) wish.Normalize();
            if (stunTimer > 0) { wish = Vector3.zero; jump = false; }
            float speed = sprint ? 7.6f : 5f;
            if (CarriedCount > 0) speed *= 0.88f;
            if (cc.isGrounded)
            {
                if (vy < 0) vy = -2f;
                if (jump) vy = 7.2f;
            }
            vy -= 20f * Time.deltaTime;
            cc.Move((wish * speed + Vector3.up * vy) * Time.deltaTime);
            transform.rotation = Quaternion.Euler(0, yaw, 0);
        }

        public void Teleport(Vector3 pos, float newYaw)
        {
            bool was = cc.enabled;
            cc.enabled = false;
            transform.position = pos;
            yaw = newYaw;
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            cc.enabled = was;
            lastPos = pos;
            netPos = pos;
            vy = 0;
            if (Net.Authority) teleportSeq++;
        }

        // ------------------------------------------------------------------ weapons

        public WeaponInstance Find(WeaponDef def)
        {
            foreach (var w in weapons) if (w.def == def) return w;
            return null;
        }

        public void GiveWeapon(WeaponDef def, int rarity)
        {
            var w = Find(def);
            if (w != null)
            {
                w.rarity = Mathf.Max(w.rarity, rarity);
                if (def.c4) w.mag++;
                else w.reserve += def.mag * 3;
                return;
            }
            w = new WeaponInstance(def, rarity);
            if (def.c4) { w.mag = 1; w.reserve = 0; }
            weapons.Add(w);
        }

        public void Select(int i)
        {
            if (i < 0 || i >= weapons.Count || i == cur) return;
            var old = Weapon;
            if (old != null && Net.Authority) old.reloadEnd = -1f;
            cur = i;
            selectHold = 0.4f;
        }

        public void StartReload()
        {
            var w = Weapon;
            if (w == null || w.Reloading || w.mag >= w.def.mag || w.def.hack || w.def.c4) return;
            if (!w.def.taser && w.reserve <= 0) return;
            w.reloadEnd = Time.time + w.def.reload;
            Sound2D("reload", 0.6f);
        }

        /// <summary>Use the current weapon from origin along dir. Returns true if something left the barrel.</summary>
        public bool Fire(Vector3 origin, Vector3 dir)
        {
            var w = Weapon;
            if (w == null || dead || stunTimer > 0 || vehicle != null || w.def.hack) return false;
            if (Time.time < w.nextFire || w.Reloading) return false;
            if (jamTimer > 0)
            {
                w.nextFire = Time.time + 0.4f;
                Sound2D("error", 0.5f);
                Toast("WEAPON JAMMED - you were hacked", Color.red);
                return false;
            }
            if (w.mag <= 0)
            {
                if (w.def.c4) Toast("No C4 charges left - buy more in the shop (B)", Color.gray);
                else StartReload();
                return false;
            }

            Vector3 muzzle = model != null ? model.MuzzlePos : origin;
            invulnTimer = 0;

            if (w.def.c4)
            {
                RaycastHit plant;
                if (!Combat.Raycast(origin, dir, w.def.range, HitRoot, out plant)) { w.nextFire = Time.time + 0.3f; Toast("Aim at a wall, door or the ground within reach", Color.gray); return false; }
                w.mag--;
                w.nextFire = Time.time + w.def.interval;
                Vector3 at = plant.point + plant.normal * 0.1f;
                C4Charge.Place(at, this, false);
                Net.FxC4(at);
                Sfx.Play("build", at, 0.8f);
                revealTimer = Mathf.Max(revealTimer, 6f);
                return true;
            }

            w.mag--;
            w.nextFire = Time.time + w.def.interval;
            firedTimer = 3f;

            if (w.def.rocket)
            {
                Vector3 from = origin + dir * 1.2f;
                Vector3 vel = dir * 48f;
                Projectile.Launch(from, vel, this, false);
                Net.FxRocket(from, vel);
                Sfx.Play(w.def.sfx, muzzle, 0.7f);
                if (w.mag <= 0) StartReload();
                return true;
            }

            float mult = Weapons.RarityMult(w.rarity);
            Color tracer = w.rarity > 0 ? Weapons.RarityColors[w.rarity] : w.def.tracer;
            bool marked = false;
            for (int i = 0; i < w.def.pellets; i++)
            {
                Vector3 d = Combat.Spread(dir, w.def.spread);
                Vector3 end = origin + d * w.def.range;
                RaycastHit hit;
                if (Combat.Raycast(origin, d, w.def.range, HitRoot, out hit))
                {
                    end = hit.point;
                    var target = hit.collider.GetComponentInParent<IDamageable>();
                    if (target != null)
                    {
                        float dmg = w.def.damage * mult;
                        var victim = target as Actor;
                        if (victim != null)
                        {
                            if (victim.team == team) dmg = 0;
                            else
                            {
                                if (hit.point.y > victim.transform.position.y + 1.5f && !w.def.taser) dmg *= 1.75f;
                                if (w.def.taser) victim.Stun(4.5f, this);
                            }
                        }
                        if (dmg > 0)
                        {
                            target.TakeDamage(dmg, this, hit.point);
                            marked = true;
                        }
                    }
                    Combat.Spark(hit.point, tracer, 0.14f);
                }
                Combat.Tracer(muzzle, end, tracer);
            }
            if (marked) Net.Personal(this, Net.Pm.HitMarker, "", Color.white);
            Sfx.Play(w.def.sfx, muzzle, 0.5f);
            if (w.mag <= 0) StartReload();
            return true;
        }

        // ------------------------------------------------------------------ damage, death, arrest

        public void TakeDamage(float amount, Actor attacker, Vector3 point)
        {
            if (dead || invulnTimer > 0 || amount <= 0) return;
            if (attacker != null && attacker != this && attacker.team == team) return;
            var gm = GameManager.I;
            if (gm != null && attacker != null && !attacker.IsHuman && IsHuman) amount *= gm.botDamageMult;

            if (attacker != null) { lastAttacker = attacker; lastHitFrom = attacker.transform.position; }
            else lastHitFrom = point;
            lastHitTime = Time.time;
            revealTimer = Mathf.Max(revealTimer, 2f);

            if (shield > 0)
            {
                float absorbed = Mathf.Min(shield, amount);
                shield -= absorbed;
                amount -= absorbed;
            }
            hp -= amount;
            Sound2D("hit", 0.8f);
            if (hp <= 0) Die(attacker);
        }

        public void Stun(float seconds, Actor by)
        {
            if (dead || invulnTimer > 0) return;
            stunTimer = Mathf.Max(stunTimer, seconds);
            lastAttacker = by;
            Toast("TASED! Cops can arrest you while you're down", Color.cyan);
            Sfx.Play("taser", transform.position, 0.7f);
        }

        public void AddWanted(int n)
        {
            if (team != Team.Robbers) return;
            wanted = Mathf.Clamp(wanted + n, 0, 5);
        }

        void GoDown(float respawnIn)
        {
            dead = true;
            hp = 0;
            respawnTimer = respawnIn;
            hackedBy = null;
            hackedProgress = 0;
            hackTargetId = -1;
            stunTimer = 0;
            if (vehicle != null) vehicle.Exit();
            Loot.DropAll(this);
            cc.enabled = false;
            deaths++;
        }

        public void Die(Actor killer)
        {
            if (dead) return;
            Vector3 at = transform.position;
            GoDown(6f);

            // A quarter of the wallet spills out as a lootable drop.
            float spill = spc * 0.25f;
            if (spill > 0.05f)
            {
                spc -= spill;
                Economy.TeamScore[(int)team] -= spill;
                Net.Spawn(Spawner.Drop, at + Vector3.up * 0.6f, 0, team, 0, spill, displayName);
            }

            if (killer != null && killer != this)
            {
                killer.kills++;
                if (team == Team.Robbers) Economy.Pay(killer, 2f + wanted, "Bounty: " + displayName);
                else
                {
                    Economy.Pay(killer, 3f, "Hit: " + displayName);
                    killer.AddWanted(1);
                    if (Raids.I != null) Raids.I.AddHeat(14f);
                }
                HUD.Feed(killer.displayName + "  >>  " + displayName, World.TeamColor(killer.team));
            }
            else HUD.Feed(displayName + " died", Color.gray);
            if (team == Team.Robbers) wanted = Mathf.Max(0, wanted - 2);
            BannerTo("YOU WERE TAKEN DOWN", Color.red);
        }

        /// <summary>A cop cuffs a stunned robber: jail time and half the wallet seized.</summary>
        public void Arrest(Actor cop)
        {
            if (dead || team != Team.Robbers) return;
            int stars = wanted;
            GoDown(10f);
            jailed = true;
            cop.arrests++;
            Economy.Steal(this, cop, spc * 0.5f, "Assets seized: " + displayName);
            Economy.Pay(cop, 5f + 3f * stars, "Arrest bounty: " + displayName);
            wanted = 0;
            HUD.Feed(cop.displayName + " ARRESTED " + displayName, World.CopColor);
            BannerTo("BUSTED - 10 seconds in jail", World.CopColor);
            Sfx.Play("beep", transform.position, 1f);
        }

        public void Revive(Vector3 pos, float newYaw)
        {
            dead = false;
            jailed = false;
            hp = 100f;
            stunTimer = jamTimer = 0;
            invulnTimer = 4f;
            cc.enabled = true;
            Teleport(pos, newYaw);
            foreach (var w in weapons)
            {
                if (w.def.c4 || w.def.hack) continue;
                w.mag = w.def.mag;
                w.reserve = Mathf.Max(w.reserve, w.def.mag * 3);
                w.reloadEnd = -1f;
            }
        }

        public bool UseMedkit()
        {
            if (medkits <= 0 || hp >= 100f || dead) return false;
            medkits--;
            hp = Mathf.Min(100f, hp + 60f);
            Sound2D("beep");
            Toast("Medkit used", Color.green);
            return true;
        }

        // ------------------------------------------------------------------ hacking

        /// <summary>Finish a breach on h. slack is extra range allowed for network lag.</summary>
        public bool CompleteHack(IHackable h, float slack)
        {
            if (dead || hackCooldown > 0 || !h.CanHack(this)) return false;
            if ((h.HackPoint - EyePos).magnitude > HackRange + slack) return false;
            hackCooldown = 4f;
            revealTimer = Mathf.Max(revealTimer, 4f);
            h.OnHacked(this);
            Sound2D("hack");
            return true;
        }

        public string HackName { get { return displayName + "'s wallet"; } }
        public int HackDifficulty { get { return 5; } }
        public Vector3 HackPoint { get { return Chest; } }

        public bool CanHack(Actor hacker)
        {
            return hacker != null && hacker.team != team && !dead && invulnTimer <= 0;
        }

        public void OnHacked(Actor hacker)
        {
            hackedBy = null;
            hackedProgress = 0;
            if (firewall > 0)
            {
                firewall--;
                hacker.jamTimer = 3f;
                HUD.Feed(displayName + "'s firewall blocked " + hacker.displayName, World.HackColor);
                Toast("FIREWALL blocked a hack from " + hacker.displayName, World.HackColor);
                hacker.Toast("Target firewall! Your device backfired", Color.red);
                return;
            }
            float got = Economy.Steal(this, hacker, spc * hacker.StealPct, "Wallet skimmed: " + displayName);
            jamTimer = 6f;
            revealTimer = 20f;
            hacker.hacks++;
            if (hacker.team == Team.Robbers) { if (Raids.I != null) Raids.I.AddHeat(6f); }
            HUD.Feed(hacker.displayName + " hacked " + displayName + " (" + got.ToString("0.0") + " " + Economy.Coin + ")", World.HackColor);
            BannerTo("WALLET BREACHED by " + hacker.displayName, Color.red);
            Net.Personal(this, Net.Pm.Glitch, "", Color.white, 2.5f);
            Sound2D("error");
        }

        // ------------------------------------------------------------------ replication

        public void NetWrite(BinaryWriter w)
        {
            Net.W(transform.position);
            w.Write(yaw); w.Write(pitch);
            w.Write(hp); w.Write(shield); w.Write(spc);
            w.Write((byte)((dead ? 1 : 0) | (jailed ? 2 : 0)));
            w.Write((byte)wanted);
            w.Write(stunTimer); w.Write(jamTimer); w.Write(revealTimer); w.Write(invulnTimer); w.Write(respawnTimer); w.Write(firedTimer); w.Write(hackCooldown);
            w.Write((short)kills); w.Write((short)deaths); w.Write((short)arrests); w.Write((short)hacks);
            w.Write((short)mats);
            w.Write((byte)medkits); w.Write((byte)firewall); w.Write((byte)hackRangeLvl); w.Write((byte)hackSpeedLvl); w.Write((byte)skimLvl);
            w.Write((byte)gpus); w.Write((byte)rigKits); w.Write((byte)turretKits);
            w.Write(vehicle != null ? vehicle.NetId : -1);
            w.Write((byte)carried.Count);
            w.Write(teleportSeq);
            w.Write((byte)cur);
            w.Write((byte)weapons.Count);
            foreach (var wi in weapons)
            {
                w.Write((byte)wi.def.id); w.Write((byte)wi.rarity);
                w.Write((short)wi.mag); w.Write((short)wi.reserve);
                w.Write(wi.Reloading);
            }
            w.Write(hackedBy != null ? hackedBy.NetId : -1);
            w.Write(hackedProgress);
        }

        public void NetRead(BinaryReader r)
        {
            Vector3 p = Net.RV(r);
            float y = r.ReadSingle(), pt = r.ReadSingle();
            hp = r.ReadSingle(); shield = r.ReadSingle(); spc = r.ReadSingle();
            byte flags = r.ReadByte();
            wanted = r.ReadByte();
            stunTimer = r.ReadSingle(); jamTimer = r.ReadSingle(); revealTimer = r.ReadSingle(); invulnTimer = r.ReadSingle();
            respawnTimer = r.ReadSingle(); firedTimer = r.ReadSingle(); hackCooldown = r.ReadSingle();
            kills = r.ReadInt16(); deaths = r.ReadInt16(); arrests = r.ReadInt16(); hacks = r.ReadInt16();
            mats = r.ReadInt16();
            medkits = r.ReadByte(); firewall = r.ReadByte(); hackRangeLvl = r.ReadByte(); hackSpeedLvl = r.ReadByte(); skimLvl = r.ReadByte();
            gpus = r.ReadByte(); rigKits = r.ReadByte(); turretKits = r.ReadByte();
            int vehId = r.ReadInt32();
            netCarried = r.ReadByte();
            byte seq = r.ReadByte();
            int ncur = r.ReadByte();
            int wc = r.ReadByte();
            for (int i = 0; i < wc; i++)
            {
                var def = Weapons.All[Mathf.Clamp(r.ReadByte(), 0, Weapons.All.Length - 1)];
                int rarity = r.ReadByte();
                int mag = r.ReadInt16(), reserve = r.ReadInt16();
                bool reloading = r.ReadBoolean();
                if (i >= weapons.Count) weapons.Add(new WeaponInstance(def, rarity));
                else if (weapons[i].def != def) weapons[i] = new WeaponInstance(def, rarity);
                var wi = weapons[i];
                wi.rarity = rarity; wi.mag = mag; wi.reserve = reserve;
                wi.reloadEnd = reloading ? Time.time + 1f : -1f;
            }
            while (weapons.Count > wc) weapons.RemoveAt(weapons.Count - 1);
            if (!isPlayer || selectHold <= 0) cur = ncur;
            int hackerId = r.ReadInt32();
            hackedProgress = r.ReadSingle();
            var gm = GameManager.I;
            hackedBy = hackerId >= 0 && gm != null ? gm.ActorAt(hackerId) : null;

            // Vehicle seat first, then position.
            Vehicle v = vehId >= 0 ? Net.Find(vehId) as Vehicle : null;
            if (v != vehicle)
            {
                if (vehicle != null) vehicle.Detach();
                if (v != null) v.Attach(this);
            }
            dead = (flags & 1) != 0;
            jailed = (flags & 2) != 0;

            if (isPlayer)
            {
                if (seq != teleportSeq || !netInit)
                {
                    teleportSeq = seq;
                    netInit = true;
                    if (vehicle == null)
                    {
                        Teleport(p, y);
                        if (PlayerController.I != null) PlayerController.I.SnapCamera(y);
                    }
                }
            }
            else
            {
                teleportSeq = seq;
                netPos = p;
                netYaw = y;
                pitch = pt;
                if (vehicle == null && (!netInit || (transform.position - p).sqrMagnitude > 36f))
                {
                    transform.position = p;
                    yaw = y;
                }
                netInit = true;
            }
            if (cc != null) cc.enabled = !dead && vehicle == null;
        }
    }
}
