using System.Collections.Generic;
using UnityEngine;

namespace CryptoHeist
{
    /// <summary>
    /// A cop or robber, human or bot. Owns health, shield, the SPC wallet, weapons,
    /// movement and every status effect. Controllers (player / bot) drive it.
    /// </summary>
    public class Actor : MonoBehaviour, IDamageable, IHackable
    {
        public Team team;
        public string displayName;
        public bool isPlayer;
        public int index;

        public float hp = 100f, shield;
        public float spc;
        public int wanted, mats = 10, medkits = 1, firewall, hackRangeLvl, hackSpeedLvl;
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

        // "You are being hacked" state, set by whoever is channeling on us.
        public Actor hackedBy;
        public float hackedProgress;

        public Actor lastAttacker;
        public float lastHitTime = -99f;
        public Vector3 lastHitFrom;
        public float moveSpeed;

        float vy;
        Vector3 lastPos;

        public Vector3 EyePos { get { return transform.position + Vector3.up * 1.6f; } }
        public Vector3 Chest { get { return transform.position + Vector3.up * 1.1f; } }
        public Transform HitRoot { get { return vehicle != null ? vehicle.transform : transform; } }
        public WeaponInstance Weapon { get { return weapons.Count > 0 ? weapons[Mathf.Clamp(cur, 0, weapons.Count - 1)] : null; } }
        public float HackRange { get { return 18f + 8f * hackRangeLvl; } }
        public bool Alive { get { return !dead; } }

        void OnEnable() { World.Actors.Add(this); World.Hackables.Add(this); }
        void OnDisable() { World.Actors.Remove(this); World.Hackables.Remove(this); }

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

            if (dead)
            {
                respawnTimer -= dt;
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

            if (hackedBy != null && (hackedBy.dead || hackedBy.stunTimer > 0)) { hackedBy = null; hackedProgress = 0; }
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
            model.Animate(moveSpeed, pitch, stunTimer > 0, dead);
            model.ShowBag(carried.Count > 0);
        }

        /// <summary>Walk in a world-space direction. Call once per frame, even with zero input, so gravity applies.</summary>
        public void Move(Vector3 wish, bool sprint, bool jump)
        {
            if (dead || vehicle != null || cc == null || !cc.enabled) return;
            wish.y = 0;
            if (wish.sqrMagnitude > 1f) wish.Normalize();
            if (stunTimer > 0) { wish = Vector3.zero; jump = false; }
            float speed = sprint ? 7.6f : 5f;
            if (carried.Count > 0) speed *= 0.88f;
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
            vy = 0;
        }

        // ------------------------------------------------------------------ weapons

        public void GiveWeapon(WeaponDef def, int rarity)
        {
            foreach (var w in weapons)
            {
                if (w.def != def) continue;
                w.rarity = Mathf.Max(w.rarity, rarity);
                w.reserve += def.mag * 3;
                return;
            }
            weapons.Add(new WeaponInstance(def, rarity));
        }

        public void Select(int i)
        {
            if (i < 0 || i >= weapons.Count || i == cur) return;
            var old = Weapon;
            if (old != null) old.reloadEnd = -1f;
            cur = i;
            RefreshGunModel();
        }

        public void RefreshGunModel()
        {
            var w = Weapon;
            if (w != null && model != null)
                model.SetGun(w.rarity > 0 ? Weapons.RarityColors[w.rarity] * 0.6f : new Color(0.12f, 0.12f, 0.13f), w.def.modelLength);
        }

        public void StartReload()
        {
            var w = Weapon;
            if (w == null || w.Reloading || w.mag >= w.def.mag) return;
            if (!w.def.taser && w.reserve <= 0) return;
            w.reloadEnd = Time.time + w.def.reload;
            if (isPlayer) Sfx.Play2D("reload", 0.6f);
        }

        /// <summary>Fire the current weapon from origin along dir. Returns true if a shot left the barrel.</summary>
        public bool Fire(Vector3 origin, Vector3 dir)
        {
            var w = Weapon;
            if (w == null || dead || stunTimer > 0 || vehicle != null) return false;
            if (Time.time < w.nextFire || w.Reloading) return false;
            if (jamTimer > 0)
            {
                w.nextFire = Time.time + 0.4f;
                if (isPlayer) { Sfx.Play2D("error", 0.5f); HUD.Toast("WEAPON JAMMED - you were hacked", Color.red); }
                return false;
            }
            if (w.mag <= 0) { StartReload(); return false; }

            w.mag--;
            w.nextFire = Time.time + w.def.interval;
            firedTimer = 3f;
            invulnTimer = 0;
            Vector3 muzzle = model != null ? model.MuzzlePos : origin;
            float mult = Weapons.RarityMult(w.rarity);
            Color tracer = w.rarity > 0 ? Weapons.RarityColors[w.rarity] : w.def.tracer;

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
                            if (isPlayer && PlayerController.I != null) PlayerController.I.hitMarker = 0.18f;
                        }
                    }
                    Combat.Spark(hit.point, tracer, 0.14f);
                }
                Combat.Tracer(muzzle, end, tracer);
            }
            if (isPlayer) Sfx.Play2D(w.def.sfx, 0.55f);
            else Sfx.Play(w.def.sfx, muzzle, 0.5f);
            if (w.mag <= 0) StartReload();
            return true;
        }

        // ------------------------------------------------------------------ damage, death, arrest

        public void TakeDamage(float amount, Actor attacker, Vector3 point)
        {
            if (dead || invulnTimer > 0 || amount <= 0) return;
            if (attacker != null && attacker != this && attacker.team == team) return;
            var gm = GameManager.I;
            if (gm != null && attacker != null && !attacker.isPlayer && isPlayer) amount *= gm.botDamageMult;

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
            if (isPlayer) Sfx.Play2D("hit", 0.8f);
            else if (attacker != null && attacker.isPlayer) Sfx.Play2D("hit", 0.5f);
            if (hp <= 0) Die(attacker);
        }

        public void Stun(float seconds, Actor by)
        {
            if (dead || invulnTimer > 0) return;
            stunTimer = Mathf.Max(stunTimer, seconds);
            lastAttacker = by;
            if (isPlayer) HUD.Toast("TASED! Cops can arrest you while you're down", Color.cyan);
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
                WalletDrop.Spawn(at + Vector3.up * 0.6f, spill, displayName);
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
            if (isPlayer) HUD.Banner("YOU WERE TAKEN DOWN", Color.red);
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
            if (isPlayer) HUD.Banner("BUSTED - 10 seconds in jail", World.CopColor);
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
            if (isPlayer) Sfx.Play2D("beep");
            return true;
        }

        // ------------------------------------------------------------------ being hacked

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
                if (isPlayer) HUD.Toast("FIREWALL blocked a hack from " + hacker.displayName, World.HackColor);
                if (hacker.isPlayer) HUD.Toast("Target firewall! Your device backfired", Color.red);
                return;
            }
            float got = Economy.Steal(this, hacker, spc * 0.35f, "Wallet drained: " + displayName);
            jamTimer = 6f;
            revealTimer = 20f;
            hacker.hacks++;
            if (hacker.team == Team.Robbers) { if (Raids.I != null) Raids.I.AddHeat(6f); }
            HUD.Feed(hacker.displayName + " hacked " + displayName + " (" + got.ToString("0.0") + " " + Economy.Coin + ")", World.HackColor);
            if (isPlayer)
            {
                HUD.Banner("WALLET BREACHED by " + hacker.displayName, Color.red);
                HUD.glitch = 2.5f;
                Sfx.Play2D("error");
            }
        }
    }
}
