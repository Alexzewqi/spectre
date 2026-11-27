using System.Collections.Generic;
using UnityEngine;

namespace CryptoHeist
{
    public enum Team { Cops = 0, Robbers = 1 }

    /// <summary>Anything bullets, explosions and cars can hurt.</summary>
    public interface IDamageable
    {
        void TakeDamage(float amount, Actor attacker, Vector3 point);
    }

    /// <summary>Marker for buildings and base equipment: explosives hit these for their structure damage.</summary>
    public interface IStructure { }

    /// <summary>Anything the hacking device can breach.</summary>
    public interface IHackable
    {
        string HackName { get; }
        /// <summary>How hard the breach is; the device needs about 0.6 s of uninterrupted link per point.</summary>
        int HackDifficulty { get; }
        Vector3 HackPoint { get; }
        bool CanHack(Actor hacker);
        void OnHacked(Actor hacker);
    }

    /// <summary>Anything the player can use with the E key.</summary>
    public interface IInteractable
    {
        Vector3 InteractPoint { get; }
        float InteractRange { get; }
        float HoldTime { get; }
        /// <summary>Returns null when the actor cannot use this right now.</summary>
        string Prompt(Actor a);
        void Interact(Actor a);
    }

    /// <summary>Global registries so systems never need FindObjectOfType.</summary>
    public static class World
    {
        public static readonly List<Actor> Actors = new List<Actor>();
        public static readonly List<IHackable> Hackables = new List<IHackable>();
        public static readonly List<IInteractable> Interactables = new List<IInteractable>();
        public static readonly List<Vehicle> Vehicles = new List<Vehicle>();
        public static readonly List<WalletDrop> Drops = new List<WalletDrop>();
        public static readonly List<PlayerRig> Rigs = new List<PlayerRig>();

        /// <summary>Everything belonging to one match lives under this, so a restart is one Destroy.</summary>
        public static Transform Root;

        public static readonly Color CopColor = new Color(0.25f, 0.55f, 1f);
        public static readonly Color RobberColor = new Color(1f, 0.32f, 0.25f);
        public static readonly Color CoinColor = new Color(1f, 0.82f, 0.2f);
        public static readonly Color HackColor = new Color(0.2f, 1f, 0.75f);

        public static Color TeamColor(Team t) { return t == Team.Cops ? CopColor : RobberColor; }
        public static Team Other(Team t) { return t == Team.Cops ? Team.Robbers : Team.Cops; }
        public static string TeamName(Team t) { return t == Team.Cops ? "COPS" : "ROBBERS"; }

        public static void Clear()
        {
            Actors.Clear();
            Hackables.Clear();
            Interactables.Clear();
            Vehicles.Clear();
            Drops.Clear();
            Rigs.Clear();
        }
    }
}
