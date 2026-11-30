using System.IO;
using UnityEngine;

namespace CryptoHeist
{
    /// <summary>
    /// A walk-in shop robbers can hold up. Go in, hold E at the register: SPC payout, the
    /// alarm trips, wanted stars go up and the cops are told where. Cops can secure a store
    /// while its alarm is ringing. Bots of both teams use them too.
    /// </summary>
    public class Store : MonoBehaviour, IInteractable, INetObj
    {
        public static readonly string[] Kits = { "Store_Mart", "Store_Jewel", "Store_Pawn" };
        public static readonly string[] Names = { "Mini-Mart", "Jewelry store", "Pawn shop" };
        static readonly float[] PayMin = { 7f, 16f, 10f }, PayMax = { 11f, 24f, 15f }, Hold = { 4f, 6f, 5f };
        static readonly int[] Stars = { 1, 2, 1 };

        public int type;
        public float readyAt, alarmUntil;
        bool netReady = true, netAlarm;
        Renderer lamp;

        public bool Ready { get { return Net.IsClient ? netReady : Time.time >= readyAt; } }
        public bool Alarm { get { return Net.IsClient ? netAlarm : Time.time < alarmUntil; } }
        public string Label { get { return Names[type]; } }
        /// <summary>Where a customer (or a robber) stands: just inside, in front of the counter.</summary>
        public Vector3 StandPos { get { return transform.TransformPoint(new Vector3(-1f, 0, -1.2f)); } }
        public Vector3 DoorPos { get { return transform.TransformPoint(new Vector3(0, 0, 7.2f)); } }

        public static Store Create(Transform parent, Vector3 pos, float yaw, int type)
        {
            var t = Art.Empty(Names[type], parent, pos);
            t.localRotation = Quaternion.Euler(0, yaw, 0);
            var s = t.gameObject.AddComponent<Store>();
            s.type = type;
            Kit.SpawnNatural(Kits[type], t, Vector3.zero, 0, false);

            // Solid parts. The doorway (4 m wide, front centre) stays open.
            const float e = 5.75f, h = 4.2f;
            Solid(t, new Vector3(0, h / 2, -e), new Vector3(11.8f, h, 0.3f));
            Solid(t, new Vector3(-e, h / 2, 0), new Vector3(0.3f, h, 11.8f));
            Solid(t, new Vector3(e, h / 2, 0), new Vector3(0.3f, h, 11.8f));
            Solid(t, new Vector3(-3.95f, h / 2, e), new Vector3(3.9f, h, 0.3f));
            Solid(t, new Vector3(3.95f, h / 2, e), new Vector3(3.9f, h, 0.3f));
            Solid(t, new Vector3(0, 3.85f, e), new Vector3(4f, 0.7f, 0.3f));
            Solid(t, new Vector3(0, h + 0.1f, 0), new Vector3(11.8f, 0.2f, 11.8f));
            Solid(t, new Vector3(0, 0.5f, -3.3f), new Vector3(3.4f, 1f, 0.8f));
            Solid(t, new Vector3(0, 1.3f, -5.2f), new Vector3(4.5f, 2.6f, 0.4f));
            Solid(t, new Vector3(-5.1f, 1.1f, 0.3f), new Vector3(0.9f, 2.2f, 8.2f));
            Solid(t, new Vector3(5.1f, 1.1f, 0.3f), new Vector3(0.9f, 2.2f, 8.2f));

            s.lamp = Art.Box(t, new Vector3(0, 3.55f, 5.95f), new Vector3(0.5f, 0.3f, 0.3f), Art.UnlitUnique(new Color(0.3f, 0, 0)), false).GetComponent<Renderer>();
            Net.Register(s);
            return s;
        }

        static void Solid(Transform t, Vector3 center, Vector3 size)
        {
            Art.Collider(Art.Empty("Solid", t, center), Vector3.zero, size);
        }

        void OnEnable() { World.Interactables.Add(this); }
        void OnDisable() { World.Interactables.Remove(this); }

        void Update()
        {
            bool on = Alarm && Mathf.Repeat(Time.time * 3f, 1f) < 0.5f;
            lamp.sharedMaterial.color = on ? Color.red : new Color(0.3f, 0, 0);
        }

        public void Rob(Actor robber)
        {
            if (!Net.Authority || !Ready || robber.team != Team.Robbers) return;
            readyAt = Time.time + 120f;
            alarmUntil = Time.time + 28f;
            Economy.Pay(robber, Random.Range(PayMin[type], PayMax[type]), Label + " robbed", Label.ToUpperInvariant());
            robber.AddWanted(Stars[type]);
            robber.revealTimer = Mathf.Max(robber.revealTimer, 12f);
            if (Raids.I != null) Raids.I.AddHeat(12f);
            HUD.Feed(robber.displayName + " robbed the " + Label + " - alarm ringing!", World.RobberColor);
            Sfx.Play("alarm", transform.position + Vector3.up * 3f, 0.7f);
        }

        public void Secure(Actor cop)
        {
            if (!Net.Authority || !Alarm || cop.team != Team.Cops) return;
            alarmUntil = 0;
            readyAt = Mathf.Max(readyAt, Time.time + 60f);
            Economy.Pay(cop, 3f, Label + " secured", "CITY");
            HUD.Feed(cop.displayName + " secured the " + Label, World.CopColor);
        }

        public Vector3 InteractPoint { get { return transform.TransformPoint(new Vector3(-0.6f, 1.1f, -2.8f)); } }
        public float InteractRange { get { return 3.2f; } }
        public float HoldTime { get { return Hold[type]; } }
        public string Prompt(Actor a)
        {
            if (a.team == Team.Robbers) return Ready ? "Hold E - rob the " + Label + " register" : null;
            return Alarm ? "Hold E - secure the " + Label : null;
        }
        public void Interact(Actor a) { if (a.team == Team.Robbers) Rob(a); else Secure(a); }

        public int NetId { get; set; }
        public bool NetSync { get { return true; } }
        public void NetWrite(BinaryWriter w) { w.Write(Ready); w.Write(Alarm); }
        public void NetRead(BinaryReader r) { netReady = r.ReadBoolean(); netAlarm = r.ReadBoolean(); }
    }

    /// <summary>Slow drift across the sky, wrapping around the map.</summary>
    public class Drift : MonoBehaviour
    {
        public Vector3 velocity;
        public float limit = 320f;
        void Update()
        {
            Vector3 p = transform.position + velocity * Time.deltaTime;
            if (p.x > limit) p.x = -limit; else if (p.x < -limit) p.x = limit;
            if (p.z > limit) p.z = -limit; else if (p.z < -limit) p.z = limit;
            transform.position = p;
        }
    }
}
