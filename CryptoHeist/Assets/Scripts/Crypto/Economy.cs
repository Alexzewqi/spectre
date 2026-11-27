using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace CryptoHeist
{
    public class Tx
    {
        public float time;
        public string from, to, memo;
        public float amount;
    }

    public class Block
    {
        public int index, nonce;
        public string hash, prev, miner;
        public float time;
        public List<Tx> txs;
    }

    /// <summary>
    /// The whole game runs on SpectreCoin (SPC), a simulated in-game currency.
    /// Wallets, a floating USD market price, and a real hash-linked ledger:
    /// every payment is a transaction that gets mined into a SHA-256 block.
    /// Nothing here touches a real blockchain or real money.
    /// </summary>
    public static class Economy
    {
        public const string Coin = "SPC";
        public const float BasePrice = 100f;

        public static float Price = BasePrice;
        public static readonly List<float> History = new List<float>();
        public static string News = "";
        public static float NewsUntil;
        /// <summary>Total SPC each team has hauled in. This is the match score.</summary>
        public static readonly float[] TeamScore = new float[2];
        public static readonly List<Block> Chain = new List<Block>();
        public static readonly List<Tx> Pending = new List<Tx>();
        /// <summary>Client side: size of the host's mempool.</summary>
        public static int NetPending;

        static float priceTimer, blockTimer, newsTimer, drift;
        static readonly string[] Bull = { "Exchange lists SPC - price pumps", "Whale wallet accumulating SPC", "SPC halving hype builds", "City council accepts SPC for fines" };
        static readonly string[] Bear = { "Whale dumps SPC on the market", "Regulators probe SPC mixers", "Exchange outage sparks panic selling", "Rumour: vault keys leaked" };

        public static void Reset()
        {
            Price = BasePrice;
            History.Clear();
            for (int i = 0; i < 90; i++) History.Add(BasePrice);
            News = "Market open";
            NewsUntil = 0;
            TeamScore[0] = TeamScore[1] = 0;
            Chain.Clear();
            Pending.Clear();
            priceTimer = 0; blockTimer = 0; newsTimer = 35f; drift = 0;
            Chain.Add(new Block { index = 0, nonce = 0, prev = "0000000000000000", hash = Hash("genesis"), miner = "GENESIS", txs = new List<Tx>(), time = 0 });
        }

        public static void Tick(float dt)
        {
            priceTimer += dt;
            if (priceTimer >= 1f)
            {
                priceTimer = 0;
                float noise = (UnityEngine.Random.value + UnityEngine.Random.value + UnityEngine.Random.value - 1.5f) * 0.02f;
                float revert = (BasePrice - Price) / BasePrice * 0.004f;
                drift *= 0.9f;
                Price = Mathf.Clamp(Price * (1f + noise + revert + drift), 25f, 400f);
                History.Add(Price);
                if (History.Count > 90) History.RemoveAt(0);
            }
            newsTimer -= dt;
            if (newsTimer <= 0)
            {
                newsTimer = UnityEngine.Random.Range(40f, 75f);
                bool up = UnityEngine.Random.value > 0.5f;
                Shock(up ? UnityEngine.Random.Range(0.06f, 0.16f) : -UnityEngine.Random.Range(0.06f, 0.16f), up ? Bull[UnityEngine.Random.Range(0, Bull.Length)] : Bear[UnityEngine.Random.Range(0, Bear.Length)]);
            }
            blockTimer += dt;
            if (blockTimer >= 8f)
            {
                blockTimer = 0;
                MineBlock();
            }
        }

        /// <summary>Market-moving event. pct is spread over the next few seconds.</summary>
        public static void Shock(float pct, string news)
        {
            drift += pct * 0.12f;
            News = news;
            NewsUntil = Time.time + 9f;
            Net.TextNews(news);
        }

        /// <summary>Client side: take the host's price and keep a local history for the ticker.</summary>
        public static void ClientPrice(float p)
        {
            if (Mathf.Approximately(p, Price)) return;
            Price = p;
            History.Add(p);
            if (History.Count > 90) History.RemoveAt(0);
        }

        public static float UsdToSpc(float usd) { return usd / Price; }

        public static void Record(string from, string to, float amount, string memo)
        {
            Pending.Add(new Tx { time = Time.time, from = from, to = to, amount = amount, memo = memo });
        }

        /// <summary>Mint/pay SPC to an actor. Counts toward their team score.</summary>
        public static void Pay(Actor to, float amount, string memo, string from = "NETWORK")
        {
            if (to == null || amount <= 0) return;
            to.spc += amount;
            TeamScore[(int)to.team] += amount;
            Record(from, to.displayName, amount, memo);
            to.Toast("+" + amount.ToString("0.00") + " " + Coin + "  " + memo, World.CoinColor);
            to.Sound2D("coin", 0.7f);
        }

        /// <summary>Move SPC straight from one wallet to another (hacks, arrests).</summary>
        public static float Steal(Actor from, Actor to, float amount, string memo)
        {
            amount = Mathf.Min(amount, from.spc);
            if (amount <= 0) return 0;
            from.spc -= amount;
            TeamScore[(int)from.team] -= amount;
            to.spc += amount;
            TeamScore[(int)to.team] += amount;
            Record(from.displayName, to.displayName, amount, memo);
            to.Toast("+" + amount.ToString("0.00") + " " + Coin + "  " + memo, World.CoinColor);
            to.Sound2D("coin", 0.7f);
            from.Toast("-" + amount.ToString("0.00") + " " + Coin + "  " + memo, Color.red);
            return amount;
        }

        /// <summary>Spend from a wallet (shop). Does not reduce the team score.</summary>
        public static bool Spend(Actor a, float amount, string memo)
        {
            if (a.spc < amount) return false;
            a.spc -= amount;
            Record(a.displayName, "MARKET", amount, memo);
            return true;
        }

        /// <summary>Income that goes to the team pot rather than a wallet (mining, salaries).</summary>
        public static void TeamIncome(Team t, float amount, string memo, string from)
        {
            TeamScore[(int)t] += amount;
            Record(from, World.TeamName(t) + "-POOL", amount, memo);
        }

        static string Hash(string s)
        {
            using (var sha = SHA256.Create())
            {
                var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(s));
                var sb = new StringBuilder(bytes.Length * 2);
                for (int i = 0; i < bytes.Length; i++) sb.Append(bytes[i].ToString("x2"));
                return sb.ToString();
            }
        }

        static void MineBlock()
        {
            if (Pending.Count == 0) return;
            var prev = Chain[Chain.Count - 1];
            var sb = new StringBuilder();
            sb.Append(prev.hash);
            for (int i = 0; i < Pending.Count; i++)
            {
                var t = Pending[i];
                sb.Append(t.from).Append('>').Append(t.to).Append(':').Append(t.amount.ToString("0.0000")).Append(';');
            }
            string body = sb.ToString();
            // Tiny proof-of-work: find a nonce whose hash starts with "00".
            int nonce = 0;
            string hash = Hash(body + nonce);
            while (!(hash[0] == '0' && hash[1] == '0') && nonce < 1500)
            {
                nonce++;
                hash = Hash(body + nonce);
            }
            Chain.Add(new Block
            {
                index = prev.index + 1,
                nonce = nonce,
                prev = prev.hash,
                hash = hash,
                miner = "RIG-" + UnityEngine.Random.Range(1, 10).ToString("00"),
                time = Time.time,
                txs = new List<Tx>(Pending)
            });
            Pending.Clear();
            Net.SendBlock(Chain[Chain.Count - 1]);
            if (Chain.Count > 40) Chain.RemoveAt(0);
        }
    }

    public class ShopItem
    {
        public string name, desc;
        public float usd;
        /// <summary>Returns a reason the item can't be bought, or null.</summary>
        public Func<Actor, string> blocked;
        public Action<Actor> apply;
    }

    /// <summary>The market: weapons, gear, hacking upgrades and base equipment. Priced in USD, paid in SPC.</summary>
    public static class Shop
    {
        static List<ShopItem> items;
        public static List<ShopItem> Items { get { if (items == null) Build(); return items; } }

        static void Gun(WeaponDef d)
        {
            items.Add(new ShopItem
            {
                name = d.name, usd = d.priceUsd,
                desc = d.rocket ? "Rockets - wrecks walls, doors and rigs" : d.damage + " dmg" + (d.pellets > 1 ? " x" + d.pellets : "") + ", " + d.mag + " rounds" + (d.auto ? ", full auto" : ""),
                blocked = a => a.Find(d) != null ? "OWNED" : (a.weapons.Count >= 9 ? "FULL" : null),
                apply = a => { a.GiveWeapon(d, 0); a.Select(a.weapons.Count - 1); }
            });
        }

        static void Build()
        {
            items = new List<ShopItem>();
            Gun(Weapons.Revolver); Gun(Weapons.Smg); Gun(Weapons.Shotgun); Gun(Weapons.Rifle); Gun(Weapons.Lmg); Gun(Weapons.Sniper); Gun(Weapons.Rocket);
            items.Add(new ShopItem { name = "C4 charge", usd = Weapons.C4.priceUsd, desc = "5 s fuse. The way through metal walls and doors",
                blocked = a => { var w = a.Find(Weapons.C4); return w != null && w.mag >= 6 ? "MAX" : null; }, apply = a => a.GiveWeapon(Weapons.C4, 0) });
            items.Add(new ShopItem { name = "Ammo crate", usd = 200, desc = "Refill reserve ammo for every weapon",
                blocked = a => null, apply = a => { foreach (var w in a.weapons) if (!w.def.c4 && !w.def.hack) w.reserve = Mathf.Max(w.reserve, w.def.mag * 5); } });
            items.Add(new ShopItem { name = "Rarity upgrade", usd = 1500, desc = "+15% damage on the weapon in your hands",
                blocked = a => a.Weapon == null || a.Weapon.def.taser || a.Weapon.def.hack || a.Weapon.def.c4 ? "N/A" : (a.Weapon.rarity >= 3 ? "MAX" : null),
                apply = a => a.Weapon.rarity++ });
            items.Add(new ShopItem { name = "Shield cell", usd = 400, desc = "+50 shield",
                blocked = a => a.shield >= 100 ? "FULL" : null, apply = a => a.shield = Mathf.Min(100, a.shield + 50) });
            items.Add(new ShopItem { name = "Medkit", usd = 300, desc = "Heal 60 HP with H",
                blocked = a => a.medkits >= 5 ? "MAX" : null, apply = a => a.medkits++ });
            items.Add(new ShopItem { name = "Build materials x10", usd = 250, desc = "Walls, doors, roofs and ramps (G)",
                blocked = a => a.mats >= 200 ? "MAX" : null, apply = a => a.mats += 10 });
            items.Add(new ShopItem { name = "Mining rig kit", usd = 500, desc = "Place it in your base (G), then fill it with GPUs",
                blocked = a => a.rigKits >= 5 ? "MAX" : null, apply = a => a.rigKits++ });
            items.Add(new ShopItem { name = "GPU", usd = 600, desc = "Slot into a rig (E). Each one mines SPC around the clock",
                blocked = a => a.gpus >= 12 ? "MAX" : null, apply = a => a.gpus++ });
            items.Add(new ShopItem { name = "Auto-turret kit", usd = 1500, desc = "Place it (G) to guard your base. Shoots enemies on sight",
                blocked = a => a.turretKits >= 4 ? "MAX" : null, apply = a => a.turretKits++ });
            items.Add(new ShopItem { name = "Firewall x2", usd = 500, desc = "Blocks the next 2 wallet hacks and backfires on the hacker",
                blocked = a => a.firewall >= 4 ? "MAX" : null, apply = a => a.firewall += 2 });
            items.Add(new ShopItem { name = "Skimmer firmware", usd = 700, desc = "Hacking device steals +5% of the victim's wallet",
                blocked = a => a.skimLvl >= 3 ? "MAX" : null, apply = a => a.skimLvl++ });
            items.Add(new ShopItem { name = "Signal booster", usd = 800, desc = "Hacking device range +4 m",
                blocked = a => a.hackRangeLvl >= 3 ? "MAX" : null, apply = a => a.hackRangeLvl++ });
            items.Add(new ShopItem { name = "Decryptor chip", usd = 900, desc = "Hacks finish 20% faster",
                blocked = a => a.hackSpeedLvl >= 2 ? "MAX" : null, apply = a => a.hackSpeedLvl++ });
        }

        /// <summary>Runs on the host (or offline). Clients ask for it through Net.DoBuy.</summary>
        public static bool Buy(Actor a, int index)
        {
            if (a == null || a.dead || index < 0 || index >= Items.Count) return false;
            var item = Items[index];
            if (item.blocked(a) != null) return false;
            float cost = Economy.UsdToSpc(item.usd);
            if (!Economy.Spend(a, cost, "Shop: " + item.name)) { a.Toast("Not enough SPC", Color.red); return false; }
            item.apply(a);
            a.Sound2D("coin");
            a.Toast("Bought " + item.name, World.CoinColor);
            return true;
        }
    }
}
