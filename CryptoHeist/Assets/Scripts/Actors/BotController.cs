using System;
using System.Collections.Generic;
using UnityEngine;

namespace CryptoHeist
{
    /// <summary>
    /// AI for both teams. Bots sense enemies, fight, tase and arrest, hack wallets,
    /// and pick team objectives: ATM jobs, vault heists, loot runs, hideout raids,
    /// rig repairs, supply drops and patrols.
    /// </summary>
    public class BotController : MonoBehaviour
    {
        public Actor a;
        public bool hacker;

        Actor target;
        bool targetVisible;
        float senseTimer, seenFor, lostFor, burstTimer, strafeTimer, strafeDir = 1f, hackChannel;

        // Current errand.
        bool hasTask;
        Vector3 taskPos;
        float taskArrive, taskChannelTime, taskChannel, taskTimeout;
        Func<bool> taskValid;
        Action taskDone;

        // Path following.
        readonly List<Vector3> path = new List<Vector3>();
        int pathIndex;
        Vector3 pathGoal;
        float repathTimer, stuckTimer, unstickTimer;
        Vector3 stuckPos, unstickDir;

        float aimError, reaction;

        void Start()
        {
            aimError = UnityEngine.Random.Range(2.2f, 4.5f);
            reaction = UnityEngine.Random.Range(0.35f, 0.7f);
            senseTimer = UnityEngine.Random.value * 0.3f;
            repathTimer = UnityEngine.Random.value;
            stuckPos = transform.position;
        }

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null || !gm.Playing || !Net.Authority) return;
            float dt = Time.deltaTime;
            if (a.dead)
            {
                DropHack();
                target = null;
                hasTask = false;
                path.Clear();
                return;
            }
            if (a.stunTimer > 0) { DropHack(); a.Move(Vector3.zero, false, false); return; }

            senseTimer -= dt;
            if (senseTimer <= 0) { senseTimer = 0.25f; Sense(); }
            if (a.hp < 45f) a.UseMedkit();

            if (target != null && WantsFight()) Fight(dt);
            else { DropHack(); RunTask(dt); }
        }

        // ------------------------------------------------------------------ sensing

        void Sense()
        {
            Actor best = null;
            float bestD = float.MaxValue;
            var actors = World.Actors;
            for (int i = 0; i < actors.Count; i++)
            {
                var o = actors[i];
                if (o.team == a.team || o.dead || o.invulnTimer > 0) continue;
                float d = (o.transform.position - transform.position).sqrMagnitude;
                float range = (o.firedTimer > 0 || o.revealTimer > 0) ? 75f : 50f;
                if (d > range * range || d >= bestD) continue;
                if (!Combat.HasLOS(a.EyePos, o.Chest, a.HitRoot, o.HitRoot)) continue;
                best = o; bestD = d;
            }
            if (best != null)
            {
                if (best != target) seenFor = 0;
                target = best;
                targetVisible = true;
                lostFor = 0;
                return;
            }
            targetVisible = false;
            // Remember whoever shot us, and keep hunting a lost target briefly.
            if (target == null && a.lastAttacker != null && !a.lastAttacker.dead && Time.time - a.lastHitTime < 4f && a.lastAttacker.team != a.team)
                target = a.lastAttacker;
            if (target != null)
            {
                lostFor += 0.25f;
                if (target.dead || lostFor > 5f) target = null;
            }
        }

        bool WantsFight()
        {
            float d = Vector3.Distance(target.transform.position, transform.position);
            if (a.carried.Count > 0) return targetVisible && d < 14f;      // loot carriers keep running
            if (!targetVisible && hasTask && taskChannelTime > 0 && taskChannel > 0) return false;   // finish the job in progress
            return true;
        }

        // ------------------------------------------------------------------ combat

        int BestGun()
        {
            int best = 0;
            float price = -1;
            for (int i = 0; i < a.weapons.Count; i++)
            {
                var w = a.weapons[i];
                if (w.def.taser || w.def.hack || w.def.c4 || w.def.rocket) continue;
                float p = w.def.priceUsd + w.rarity * 500f;
                if (p > price && (w.mag > 0 || w.reserve > 0)) { price = p; best = i; }
            }
            return best;
        }

        int TaserIndex()
        {
            for (int i = 0; i < a.weapons.Count; i++) if (a.weapons[i].def.taser) return i;
            return -1;
        }

        void Fight(float dt)
        {
            Vector3 to = target.Chest - a.EyePos;
            float d = to.magnitude;

            // Cops close in on a stunned robber and slap the cuffs on.
            if (a.team == Team.Cops && target.stunTimer > 0.2f && d < 30f)
            {
                DropHack();
                if (d < 2.6f) { target.Arrest(a); target = null; return; }
                FollowPath(target.transform.position, true);
                return;
            }

            if (!targetVisible)
            {
                DropHack();
                FollowPath(target.transform.position, true);
                return;
            }

            int taser = TaserIndex();
            bool useTaser = taser >= 0 && d < 11f && target.stunTimer <= 0 && a.weapons[taser].mag > 0 && !a.weapons[taser].Reloading && target.team == Team.Robbers;
            a.Select(useTaser ? taser : BestGun());

            Face(to);
            float prefer = useTaser ? 6f : (a.Weapon != null && a.Weapon.def == Weapons.Shotgun ? 9f : 17f);
            Vector3 flat = new Vector3(to.x, 0, to.z).normalized;
            Vector3 right = new Vector3(flat.z, 0, -flat.x);
            strafeTimer -= dt;
            if (strafeTimer <= 0) { strafeTimer = UnityEngine.Random.Range(0.6f, 1.6f); strafeDir = UnityEngine.Random.value > 0.5f ? 1f : -1f; }
            Vector3 wish = right * strafeDir * 0.7f;
            if (d > prefer + 4f) wish += flat;
            else if (d < prefer - 5f) wish -= flat * 0.7f;
            Vector3 next = transform.position + wish.normalized * 1.2f;
            if (City.I.IsBlockedAt(next)) { strafeDir = -strafeDir; wish = d > prefer ? flat : Vector3.zero; }
            a.Move(wish, false, false);

            ShootAt(target, dt);
            TryHack(dt, d);
        }

        void ShootAt(Actor t, float dt)
        {
            seenFor += dt;
            if (seenFor < reaction) return;
            var w = a.Weapon;
            if (w == null) return;
            if (w.mag <= 0) { a.StartReload(); return; }
            // Full-auto weapons fire in bursts so bots are beatable.
            burstTimer -= dt;
            if (w.def.auto)
            {
                if (burstTimer < -0.55f) burstTimer = UnityEngine.Random.Range(0.35f, 0.8f);
                if (burstTimer < 0) return;
            }
            Vector3 aim = t.Chest - a.EyePos;
            float err = aimError * (1f + t.moveSpeed * 0.12f);
            a.pitch = Mathf.Asin(Mathf.Clamp(aim.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
            a.Fire(a.EyePos, Combat.Spread(aim.normalized, err));
        }

        void TryHack(float dt, float dist)
        {
            if (!hacker || a.hackCooldown > 0 || dist > a.HackRange || target.spc < 2f || !target.CanHack(a))
            {
                DropHack();
                return;
            }
            hackChannel += dt;
            target.hackedBy = a;
            target.hackedProgress = hackChannel / 4.5f;
            if (hackChannel >= 4.5f)
            {
                var t = target;
                DropHack();
                a.hackCooldown = UnityEngine.Random.Range(22f, 40f);
                t.OnHacked(a);
            }
        }

        void DropHack()
        {
            hackChannel = 0;
            if (target != null && target.hackedBy == a) { target.hackedBy = null; target.hackedProgress = 0; }
        }

        void Face(Vector3 dir)
        {
            if (dir.sqrMagnitude < 0.001f) return;
            float want = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            a.yaw = Mathf.MoveTowardsAngle(a.yaw, want, 540f * Time.deltaTime);
        }

        // ------------------------------------------------------------------ errands

        void SetTask(Vector3 pos, float arrive, float channel, Func<bool> valid, Action done, float timeout = 45f)
        {
            hasTask = true;
            taskPos = pos;
            taskArrive = arrive;
            taskChannelTime = channel;
            taskChannel = 0;
            taskValid = valid;
            taskDone = done;
            taskTimeout = timeout;
        }

        void RunTask(float dt)
        {
            taskTimeout -= dt;
            if (!hasTask || taskTimeout <= 0 || (taskValid != null && !taskValid())) ChooseTask();
            if (!hasTask) { a.Move(Vector3.zero, false, false); return; }

            Vector3 d = taskPos - transform.position;
            d.y = 0;
            if (d.magnitude > taskArrive)
            {
                taskChannel = 0;
                FollowPath(taskPos, a.carried.Count > 0 || (Raids.I != null && (Raids.I.Alarm || Raids.I.hideoutRaid)));
                return;
            }
            a.Move(Vector3.zero, false, false);
            Face(d);
            a.pitch = 0;
            taskChannel += dt;
            if (taskChannel >= taskChannelTime)
            {
                hasTask = false;
                if (taskDone != null) taskDone();
            }
        }

        void ChooseTask()
        {
            hasTask = false;
            var R = Raids.I;
            var C = City.I;
            Vector3 pos = transform.position;
            float roll = UnityEngine.Random.value;

            // Top up the loadout whenever we're thinking.
            BotShop();

            if (a.team == Team.Robbers)
            {
                if (a.carried.Count > 0)
                {
                    SetTask(C.depositPoint, 2.5f, 0.5f, () => a.carried.Count > 0, null, 90f);
                    return;
                }
                var dropped = R.NearestLoot(pos, Loot.S.Dropped);
                if (dropped != null && (dropped.transform.position - pos).sqrMagnitude < 70f * 70f)
                {
                    SetTask(dropped.transform.position, 0.8f, 0f, () => dropped.state == Loot.S.Dropped, null, 25f);
                    return;
                }
                if (R.heist == Raids.HeistState.Active && C.vaultDoor.open && a.index % 3 != 2)
                {
                    var l = R.NearestLoot(pos, Loot.S.InVault);
                    if (l != null)
                    {
                        SetTask(l.transform.position, 0.8f, 0f, () => l.state == Loot.S.InVault && R.heist == Raids.HeistState.Active, null, 40f);
                        return;
                    }
                }
                if (R.hideoutRaid)
                {
                    SetTask(C.hideoutPoints[UnityEngine.Random.Range(0, C.hideoutPoints.Count)], 2f, 3f, () => R.hideoutRaid, null, 20f);
                    return;
                }
                if (R.BotsShouldHeist && a.index % 2 == 0)
                {
                    SetTask(C.vaultDoor.StandPos, 2.2f, 5f, () => R.heist == Raids.HeistState.Ready, () => C.vaultDoor.OnHacked(a), 80f);
                    return;
                }
                if (roll < 0.2f)
                {
                    MiningRig dead = null;
                    foreach (var r in C.rigs) if (!r.active) { dead = r; break; }
                    if (dead != null)
                    {
                        SetTask(dead.transform.position, 3.2f, 3f, () => !dead.active && !R.hideoutRaid, () => dead.Repair(a), 60f);
                        return;
                    }
                }
                if (roll < 0.4f && TaskStore()) return;
                if (roll < 0.7f && TaskAtm(4f)) return;
                if (roll < 0.8f && TaskCrate()) return;
                SetTask(C.RandomRoadPoint(), 3f, 1f, null, null, 35f);
            }
            else
            {
                if (R.hideoutRaid)
                {
                    MiningRig rig = null;
                    float bd = float.MaxValue;
                    foreach (var r in C.rigs)
                    {
                        if (!r.active) continue;
                        float d = (r.transform.position - pos).sqrMagnitude;
                        if (d < bd) { bd = d; rig = r; }
                    }
                    if (rig != null && a.index % 4 != 3)
                    {
                        SetTask(rig.transform.position, 3.2f, 3.5f, () => rig.active && R.hideoutRaid, () => rig.Seize(a), 70f);
                        return;
                    }
                    if (!R.stashHacked)
                    {
                        SetTask(C.stash.transform.position, 3.4f, 6f, () => R.hideoutRaid && !R.stashHacked, () => C.stash.OnHacked(a), 70f);
                        return;
                    }
                    SetTask(C.hideoutPoints[UnityEngine.Random.Range(0, C.hideoutPoints.Count)], 2f, 2f, () => R.hideoutRaid, null, 15f);
                    return;
                }
                var dropped = R.NearestLoot(pos, Loot.S.Dropped);
                if (dropped != null)
                {
                    SetTask(dropped.transform.position, 0.8f, 0f, () => dropped.state == Loot.S.Dropped, null, 30f);
                    return;
                }
                Store ringing = null;
                foreach (var st in C.stores)
                    if (st.Alarm && (ringing == null || (st.transform.position - pos).sqrMagnitude < (ringing.transform.position - pos).sqrMagnitude)) ringing = st;
                if (ringing != null && !R.Alarm && a.index % 2 == 0)
                {
                    // Respond to a shop alarm: go in and secure it.
                    SetTask(ringing.StandPos, 1.6f, 2.5f, () => ringing.Alarm, () => ringing.Secure(a), 45f);
                    return;
                }
                if (R.Alarm)
                {
                    var carrier = R.NearestLoot(pos, Loot.S.Carried);
                    if (carrier != null && carrier.carrier != null)
                        SetTask(carrier.carrier.transform.position, 6f, 0f, null, null, 3f);
                    else
                        SetTask(C.bankPoints[UnityEngine.Random.Range(0, C.bankPoints.Count)], 2.5f, 2f, () => R.Alarm, null, 30f);
                    return;
                }
                // Chase the most wanted robber whose position is known.
                Actor wantedGuy = null;
                foreach (var o in World.Actors)
                    if (o.team == Team.Robbers && !o.dead && o.wanted >= 2 && (o.revealTimer > 0 || o.firedTimer > 0) && (wantedGuy == null || o.wanted > wantedGuy.wanted))
                        wantedGuy = o;
                if (wantedGuy != null && roll < 0.7f)
                {
                    SetTask(wantedGuy.transform.position, 6f, 0f, null, null, 5f);
                    return;
                }
                if (roll < 0.3f && TaskAtm(3f)) return;
                if (roll < 0.5f && TaskCrate()) return;
                SetTask(C.RandomRoadPoint(), 3f, 1.5f, null, null, 35f);
            }
        }

        bool TaskAtm(float channel)
        {
            Atm best = null;
            float bd = float.MaxValue;
            foreach (var atm in City.I.atms)
            {
                if (!atm.Ready) continue;
                float d = (atm.transform.position - transform.position).sqrMagnitude + UnityEngine.Random.Range(0f, 900f);
                if (d < bd) { bd = d; best = atm; }
            }
            if (best == null) return false;
            SetTask(best.StandPos, 2f, channel, () => best.Ready, () => best.OnHacked(a), 70f);
            return true;
        }

        bool TaskStore()
        {
            Store best = null;
            float bd = float.MaxValue;
            foreach (var st in City.I.stores)
            {
                if (!st.Ready) continue;
                float d = (st.transform.position - transform.position).sqrMagnitude + UnityEngine.Random.Range(0f, 1600f);
                if (d < bd) { bd = d; best = st; }
            }
            if (best == null) return false;
            SetTask(best.StandPos, 1.6f, best.HoldTime, () => best.Ready, () => best.Rob(a), 80f);
            return true;
        }

        bool TaskCrate()
        {
            var crate = Raids.I.crate;
            if (crate == null || crate.opened) return false;
            SetTask(crate.transform.position, 2.6f, 1.2f, () => crate != null && !crate.opened, () => { if (crate != null && crate.landed) crate.Interact(a); }, 60f);
            return true;
        }

        /// <summary>Bots spend their SPC too, so they scale up over the match like the player does.</summary>
        void BotShop()
        {
            float usd = a.spc * Economy.Price;
            WeaponDef want = null;
            bool hasRifle = false, hasSmg = false;
            foreach (var w in a.weapons) { if (w.def == Weapons.Rifle) hasRifle = true; if (w.def == Weapons.Smg) hasSmg = true; }
            if (!hasRifle && usd > Weapons.Rifle.priceUsd * 1.6f) want = Weapons.Rifle;
            else if (!hasSmg && !hasRifle && usd > Weapons.Smg.priceUsd * 1.3f) want = Weapons.Smg;
            if (want != null && Economy.Spend(a, Economy.UsdToSpc(want.priceUsd), "Shop: " + want.name))
            {
                a.GiveWeapon(want, 0);
                return;
            }
            if (a.shield < 25f && usd > 1200f && Economy.Spend(a, Economy.UsdToSpc(400f), "Shop: shield cell"))
                a.shield = Mathf.Min(100f, a.shield + 50f);
        }

        // ------------------------------------------------------------------ movement

        void FollowPath(Vector3 goal, bool sprint)
        {
            float dt = Time.deltaTime;
            repathTimer -= dt;
            if (path.Count == 0 || repathTimer <= 0 || (goal - pathGoal).sqrMagnitude > 9f)
            {
                Pathfinder.Find(transform.position, goal, path);
                pathIndex = 0;
                pathGoal = goal;
                repathTimer = UnityEngine.Random.Range(1.8f, 3f);
            }

            Vector3 pos = transform.position;
            Vector3 wish;
            if (pathIndex < path.Count)
            {
                Vector3 d = path[pathIndex] - pos;
                d.y = 0;
                if (d.magnitude < 0.8f) { pathIndex++; d = (pathIndex < path.Count ? path[pathIndex] : goal) - pos; d.y = 0; }
                wish = d.normalized;
            }
            else
            {
                Vector3 d = goal - pos;
                d.y = 0;
                wish = d.magnitude > 0.3f ? d.normalized : Vector3.zero;
            }

            bool jump = false;
            if (unstickTimer > 0)
            {
                unstickTimer -= dt;
                wish = (wish * 0.4f + unstickDir).normalized;
            }
            stuckTimer += dt;
            if (stuckTimer >= 1f)
            {
                stuckTimer = 0;
                if ((pos - stuckPos).sqrMagnitude < 0.25f && wish.sqrMagnitude > 0.1f)
                {
                    // Wedged on a car, a player-built wall or another bot: sidestep, hop, and shoot cover that's in the way.
                    unstickTimer = 0.7f;
                    Vector3 side = new Vector3(wish.z, 0, -wish.x);
                    unstickDir = UnityEngine.Random.value > 0.5f ? side : -side;
                    jump = true;
                    repathTimer = 0;
                    RaycastHit hit;
                    if (Combat.Raycast(a.Chest, wish, 2.5f, a.HitRoot, out hit) && hit.collider.GetComponentInParent<BuildPiece>() != null)
                    {
                        a.Select(BestGun());
                        a.Fire(a.Chest, wish);
                    }
                }
                stuckPos = pos;
            }

            if (targetVisible == false || target == null) { Face(wish); a.pitch = 0; }
            a.Move(wish, sprint, jump);
        }
    }
}
