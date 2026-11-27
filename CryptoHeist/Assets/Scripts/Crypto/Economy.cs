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
                float noise = (Random.value + Random.value + Random.value - 1.5f) * 0.02f;
                float revert = (BasePrice - Price) / BasePrice * 0.004f;
                drift *= 0.9f;
                Price = Mathf.Clamp(Price * (1f + noise + revert + drift), 25f, 400f);
                History.Add(Price);
                if (History.Count > 90) History.RemoveAt(0);
            }
            newsTimer -= dt;
            if (newsTimer <= 0)
            {
                newsTimer = Random.Range(40f, 75f);
                bool up = Random.value > 0.5f;
                Shock(up ? Random.Range(0.06f, 0.16f) : -Random.Range(0.06f, 0.16f), up ? Bull[Random.Range(0, Bull.Length)] : Bear[Random.Range(0, Bear.Length)]);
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
            if (to.isPlayer)
            {
                HUD.Toast("+" + amount.ToString("0.00") + " " + Coin + "  " + memo, World.CoinColor);
                Sfx.Play2D("coin", 0.7f);
            }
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
            if (to.isPlayer) { HUD.Toast("+" + amount.ToString("0.00") + " " + Coin + "  " + memo, World.CoinColor); Sfx.Play2D("coin", 0.7f); }
            if (from.isPlayer) HUD.Toast("-" + amount.ToString("0.00") + " " + Coin + "  " + memo, Color.red);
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
                miner = "RIG-" + Random.Range(1, 10).ToString("00"),
                time = Time.time,
                txs = new List<Tx>(Pending)
            });
            Pending.Clear();
            if (Chain.Count > 40) Chain.RemoveAt(0);
        }
    }
}
