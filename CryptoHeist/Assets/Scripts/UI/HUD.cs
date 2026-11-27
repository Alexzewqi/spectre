using System;
using System.Collections.Generic;
using UnityEngine;

namespace CryptoHeist
{
    public class ShopItem
    {
        public string name, desc;
        public float usd;
        /// <summary>Returns a reason the item can't be bought, or null.</summary>
        public Func<Actor, string> blocked;
        public Action<Actor> apply;
    }

    /// <summary>
    /// The whole interface, drawn with IMGUI so it needs no canvases, fonts or prefabs:
    /// menus, health/shield, wallet and price ticker, minimap, kill feed, shop,
    /// block explorer, scoreboard and the hacking minigame.
    /// </summary>
    public class HUD : MonoBehaviour
    {
        public static bool shopOpen, ledgerOpen;
        public static string prompt;
        public static float glitch;

        class Msg { public string text; public Color color; public float until; }
        static readonly List<Msg> feed = new List<Msg>();
        static readonly List<Msg> toasts = new List<Msg>();
        static Msg banner;

        static GUIStyle label, button;
        static List<ShopItem> shop;
        float W;                  // virtual width at 1080 virtual height
        const float H = 1080f;

        public static void ResetStatic()
        {
            shopOpen = ledgerOpen = false;
            prompt = null;
            glitch = 0;
            feed.Clear();
            toasts.Clear();
            banner = null;
        }

        public static void Feed(string text, Color c)
        {
            feed.Add(new Msg { text = text, color = c, until = Time.time + 7f });
            if (feed.Count > 7) feed.RemoveAt(0);
        }

        public static void Toast(string text, Color c)
        {
            if (toasts.Count > 0 && toasts[toasts.Count - 1].text == text) { toasts[toasts.Count - 1].until = Time.time + 3f; return; }
            toasts.Add(new Msg { text = text, color = c, until = Time.time + 3.5f });
            if (toasts.Count > 4) toasts.RemoveAt(0);
        }

        public static void Banner(string text, Color c)
        {
            banner = new Msg { text = text, color = c, until = Time.time + 4.5f };
            Sfx.Play2D("beep", 0.6f);
        }

        // ------------------------------------------------------------------ drawing helpers

        static void Box(Rect r, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        static void Text(Rect r, string s, int size, Color c, TextAnchor anchor = TextAnchor.UpperLeft, bool bold = false)
        {
            label.fontSize = size;
            label.alignment = anchor;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.normal.textColor = new Color(0, 0, 0, c.a * 0.85f);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), s, label);
            label.normal.textColor = c;
            GUI.Label(r, s, label);
        }

        static void Bar(Rect r, float frac, Color fill, Color back)
        {
            Box(r, back);
            Box(new Rect(r.x + 2, r.y + 2, (r.width - 4) * Mathf.Clamp01(frac), r.height - 4), fill);
        }

        static bool Button(Rect r, string s, int size = 24)
        {
            button.fontSize = size;
            return GUI.Button(r, s, button);
        }

        static string Spc(float v) { return v.ToString("0.00") + " " + Economy.Coin; }

        // ------------------------------------------------------------------ main

        void Update()
        {
            if (glitch > 0) glitch -= Time.unscaledDeltaTime;
        }

        void OnGUI()
        {
            var gm = GameManager.I;
            if (gm == null) return;
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { wordWrap = false, richText = false, clipping = TextClipping.Overflow };
                button = new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold };
            }
            float s = Screen.height / H;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            W = Screen.width / s;

            if (gm.state == GameManager.State.Menu) { DrawMenu(gm); return; }
            if (gm.state == GameManager.State.Over) { DrawOver(gm); return; }

            var p = gm.player;
            if (p == null) return;
            DrawWorldTags(gm, p, s);
            DrawTop(gm, p);
            DrawMinimap(gm, p);
            DrawFeed();
            DrawVitals(p);
            DrawWeapons(p);
            DrawCrosshair(p);
            DrawHack(p);
            DrawMessages(p);
            if (Input.GetKey(KeyCode.Tab)) DrawScoreboard(gm);
            if (shopOpen) DrawShop(p);
            if (ledgerOpen) DrawLedger(p);
            DrawDamage(p);
            if (gm.paused) DrawPause(gm);
        }

        // ------------------------------------------------------------------ menu / end / pause

        void DrawMenu(GameManager gm)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Box(new Rect(0, 0, W, H), new Color(0.02f, 0.03f, 0.06f, 0.55f));
            Text(new Rect(0, 110, W, 120), "CRYPTO HEIST", 110, World.CoinColor, TextAnchor.MiddleCenter, true);
            Text(new Rect(0, 235, W, 50), "COPS  vs  ROBBERS   -   6v6 team PvP on the SpectreCoin economy", 30, Color.white, TextAnchor.MiddleCenter);

            float cx = W / 2f;
            GUI.backgroundColor = World.CopColor;
            if (Button(new Rect(cx - 430, 330, 400, 130), "PLAY AS COP\ntase, arrest, raid the hideout", 26)) gm.StartMatch(Team.Cops);
            GUI.backgroundColor = World.RobberColor;
            if (Button(new Rect(cx + 30, 330, 400, 130), "PLAY AS ROBBER\nhack ATMs, crack the vault", 26)) gm.StartMatch(Team.Robbers);
            GUI.backgroundColor = Color.white;

            string[] diff = { "EASY", "NORMAL", "HARD" };
            if (Button(new Rect(cx - 160, 485, 320, 50), "Bot difficulty: " + diff[gm.difficulty], 22)) gm.difficulty = (gm.difficulty + 1) % 3;

            string[] lines =
            {
                "WASD move   Shift sprint   Space jump   Mouse aim   LMB fire   RMB zoom   R reload   1-6 / wheel weapons",
                "Q  HACKING DEVICE - aim at an enemy, ATM, turret, car, rig or the vault door, then type the arrow-key code",
                "E  interact / drive / arrest tased robbers      G  build mode (LMB place, R wall/ramp)      H  medkit",
                "B  shop (prices in USD, paid in SPC - buy when the coin is up)      L  blockchain explorer      Tab  scoreboard",
                "",
                "Most SPC when the clock hits zero wins. The last 4 minutes are a shrinking LOCKDOWN zone.",
            };
            for (int i = 0; i < lines.Length; i++)
                Text(new Rect(0, 590 + i * 38, W, 36), lines[i], 23, i == 1 ? World.HackColor : new Color(0.85f, 0.88f, 0.95f), TextAnchor.MiddleCenter);
            Text(new Rect(0, H - 60, W, 30), "SPC is a simulated in-game currency. No real crypto, wallets or networks are involved.", 18, Color.gray, TextAnchor.MiddleCenter);
        }

        void DrawOver(GameManager gm)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Box(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.7f));
            float cops = Economy.TeamScore[0], robbers = Economy.TeamScore[1];
            Team win = cops >= robbers ? Team.Cops : Team.Robbers;
            bool won = gm.player != null && gm.player.team == win;
            Text(new Rect(0, 150, W, 110), won ? "VICTORY" : "DEFEAT", 100, won ? World.CoinColor : Color.red, TextAnchor.MiddleCenter, true);
            Text(new Rect(0, 270, W, 50), World.TeamName(win) + " WIN THE CITY", 40, World.TeamColor(win), TextAnchor.MiddleCenter, true);
            Text(new Rect(0, 350, W, 40), "COPS  " + Spc(cops) + "      ROBBERS  " + Spc(robbers), 32, Color.white, TextAnchor.MiddleCenter);
            var p = gm.player;
            if (p != null)
                Text(new Rect(0, 420, W, 40), "You: " + p.kills + " takedowns   " + p.deaths + " deaths   " + p.arrests + " arrests   " + p.hacks + " hacks   wallet " + Spc(p.spc), 26, Color.white, TextAnchor.MiddleCenter);
            DrawScoreTable(new Rect(W / 2 - 520, 490, 1040, 380));
            if (Button(new Rect(W / 2 - 170, 900, 340, 70), "BACK TO MENU")) gm.Restart();
        }

        void DrawPause(GameManager gm)
        {
            Box(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.6f));
            Text(new Rect(0, 300, W, 90), "PAUSED", 80, Color.white, TextAnchor.MiddleCenter, true);
            if (Button(new Rect(W / 2 - 170, 450, 340, 70), "RESUME")) gm.SetPaused(false);
            if (Button(new Rect(W / 2 - 170, 540, 340, 70), "QUIT TO MENU")) gm.Restart();
        }

        // ------------------------------------------------------------------ top bar, minimap, feed

        void DrawTop(GameManager gm, Actor p)
        {
            float cx = W / 2f;
            Box(new Rect(cx - 330, 12, 660, 64), new Color(0, 0, 0, 0.45f));
            Text(new Rect(cx - 320, 14, 240, 34), "COPS", 20, World.CopColor, TextAnchor.UpperLeft, true);
            Text(new Rect(cx - 320, 36, 240, 34), Spc(Economy.TeamScore[0]), 28, Color.white, TextAnchor.UpperLeft, true);
            Text(new Rect(cx + 80, 14, 240, 34), "ROBBERS", 20, World.RobberColor, TextAnchor.UpperRight, true);
            Text(new Rect(cx + 80, 36, 240, 34), Spc(Economy.TeamScore[1]), 28, Color.white, TextAnchor.UpperRight, true);
            bool late = gm.storm != null && gm.storm.Active;
            Text(new Rect(cx - 80, 14, 160, 60), Raids.Clock(gm.timeLeft), 44, late ? new Color(0.8f, 0.4f, 1f) : Color.white, TextAnchor.MiddleCenter, true);

            string obj = late && !gm.storm.Inside(p.transform.position) ? "!! OUTSIDE THE LOCKDOWN ZONE - get back inside !!" : Raids.I.Objective(p.team);
            if (late && gm.storm.Inside(p.transform.position)) obj = "LOCKDOWN closing in  |  " + obj;
            Text(new Rect(0, 82, W, 30), obj, 22, new Color(1f, 0.95f, 0.8f), TextAnchor.MiddleCenter, true);

            // Market ticker with sparkline.
            Rect t = new Rect(20, 20, 330, 92);
            Box(t, new Color(0, 0, 0, 0.45f));
            float first = Economy.History.Count > 0 ? Economy.History[0] : Economy.Price;
            bool up = Economy.Price >= first;
            Color pc = up ? new Color(0.3f, 1f, 0.5f) : new Color(1f, 0.4f, 0.35f);
            Text(new Rect(30, 22, 200, 30), "SPC / USD", 18, Color.gray);
            Text(new Rect(30, 42, 200, 40), "$" + Economy.Price.ToString("0.00"), 32, pc, TextAnchor.UpperLeft, true);
            float min = float.MaxValue, max = float.MinValue;
            foreach (float v in Economy.History) { if (v < min) min = v; if (v > max) max = v; }
            float span = Mathf.Max(1f, max - min);
            for (int i = 0; i < Economy.History.Count; i++)
            {
                float hgt = 6f + (Economy.History[i] - min) / span * 50f;
                Box(new Rect(170 + i * 1.9f, 100 - hgt, 1.9f, 2.5f), pc);
            }
            if (Time.time < Economy.NewsUntil)
                Text(new Rect(20, 116, 700, 28), "NEWS: " + Economy.News, 20, World.CoinColor, TextAnchor.UpperLeft, true);
        }

        Vector2 MapPoint(Rect r, Vector3 world)
        {
            float u = (world.x + City.Half) / (2f * City.Half), v = (world.z + City.Half) / (2f * City.Half);
            return new Vector2(r.x + u * r.width, r.y + (1f - v) * r.height);
        }

        void Dot(Rect map, Vector3 world, float size, Color c)
        {
            Vector2 m = MapPoint(map, world);
            if (m.x < map.x || m.y < map.y || m.x > map.xMax || m.y > map.yMax) return;
            Box(new Rect(m.x - size / 2f, m.y - size / 2f, size, size), c);
        }

        void DrawMinimap(GameManager gm, Actor p)
        {
            Rect r = new Rect(W - 290, 20, 270, 270);
            Box(new Rect(r.x - 4, r.y - 4, r.width + 8, r.height + 8), new Color(0, 0, 0, 0.6f));
            GUI.DrawTexture(r, City.I.mapTex);

            var city = City.I;
            foreach (var atm in city.atms) Dot(r, atm.transform.position, 5, atm.Ready ? World.HackColor : new Color(0.4f, 0.1f, 0.1f));
            foreach (var l in Raids.I.loot)
                if (l.state == Loot.S.Dropped || l.state == Loot.S.Carried) Dot(r, l.transform.position, 6, World.CoinColor);
            foreach (var v in World.Vehicles) Dot(r, v.transform.position, 4, new Color(0.7f, 0.7f, 0.7f));
            foreach (var d in World.Drops) Dot(r, d.transform.position, 4, World.CoinColor);
            if (Raids.I.crate != null) Dot(r, Raids.I.crate.transform.position, 9, new Color(0.4f, 0.75f, 1f));

            bool blink = Mathf.Repeat(Time.time * 2f, 1f) < 0.5f;
            if (Raids.I.Alarm && blink) Dot(r, city.bankCenter, 16, Color.red);
            if (Raids.I.hideoutRaid && blink) Dot(r, city.hideoutCenter, 16, Color.red);

            foreach (var a in World.Actors)
            {
                if (a == p || a.dead) continue;
                if (a.team == p.team) Dot(r, a.transform.position, 6, World.TeamColor(a.team));
                else if (a.revealTimer > 0 || a.firedTimer > 0) Dot(r, a.transform.position, 7, Color.red);
            }

            if (gm.storm != null && gm.storm.Active)
            {
                for (int i = 0; i < 72; i++)
                {
                    float ang = i / 72f * Mathf.PI * 2f;
                    Dot(r, gm.storm.center + new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * gm.storm.radius, 3, new Color(0.8f, 0.4f, 1f));
                }
            }

            // Player marker with a heading tail.
            Vector3 pos = p.transform.position;
            Vector3 fwd = Quaternion.Euler(0, p.vehicle != null ? p.vehicle.transform.eulerAngles.y : p.yaw, 0) * Vector3.forward;
            for (int i = 1; i <= 4; i++) Dot(r, pos + fwd * i * 5f, 3, Color.white);
            Dot(r, pos, 9, Color.white);

            Text(new Rect(r.x, r.yMax + 6, r.width, 22), "gold VAULT   blue STATION   red HIDEOUT", 15, Color.gray, TextAnchor.UpperCenter);
        }

        void DrawFeed()
        {
            float y = 300;
            for (int i = feed.Count - 1; i >= 0; i--) if (Time.time > feed[i].until) feed.RemoveAt(i);
            foreach (var m in feed)
            {
                Text(new Rect(W - 820, y, 800, 26), m.text, 19, m.color, TextAnchor.UpperRight, true);
                y += 26;
            }
        }

        // ------------------------------------------------------------------ vitals / weapons

        void DrawVitals(Actor p)
        {
            float x = 24, y = H - 150;
            Box(new Rect(x - 8, y - 46, 420, 180), new Color(0, 0, 0, 0.4f));
            Text(new Rect(x, y - 42, 400, 34), Spc(p.spc), 30, World.CoinColor, TextAnchor.UpperLeft, true);
            Text(new Rect(x + 210, y - 34, 200, 26), "= $" + (p.spc * Economy.Price).ToString("0"), 20, Color.gray);
            Bar(new Rect(x, y, 400, 22), p.shield / 100f, new Color(0.3f, 0.65f, 1f), new Color(0, 0, 0, 0.6f));
            Bar(new Rect(x, y + 26, 400, 30), p.hp / 100f, p.hp > 35 ? new Color(0.35f, 0.9f, 0.4f) : new Color(1f, 0.3f, 0.25f), new Color(0, 0, 0, 0.6f));
            Text(new Rect(x + 8, y + 27, 200, 28), Mathf.CeilToInt(Mathf.Max(0, p.hp)) + " HP   " + Mathf.CeilToInt(p.shield) + " SH", 19, Color.white, TextAnchor.MiddleLeft, true);

            string extras = "Medkits " + p.medkits + " [H]    Mats " + p.mats + " [G]    Firewall " + p.firewall;
            Text(new Rect(x, y + 62, 400, 24), extras, 18, Color.white);
            if (p.team == Team.Robbers)
            {
                string stars = "";
                for (int i = 0; i < 5; i++) stars += i < p.wanted ? "* " : "- ";
                Text(new Rect(x, y + 88, 400, 30), "WANTED  " + stars, 24, p.wanted > 0 ? new Color(1f, 0.5f, 0.2f) : Color.gray, TextAnchor.UpperLeft, true);
            }
            else
                Text(new Rect(x, y + 88, 400, 30), "Arrests " + p.arrests + "    Warrant " + Mathf.RoundToInt(Raids.I.warrant) + "%", 20, World.CopColor, TextAnchor.UpperLeft, true);
            if (p.carried.Count > 0)
                Text(new Rect(0, H - 250, W, 34), "CARRYING " + p.carried.Count + " COLD WALLET" + (p.carried.Count > 1 ? "S" : "") + " - deliver to the HIDEOUT stash server", 26, World.CoinColor, TextAnchor.MiddleCenter, true);
        }

        void DrawWeapons(Actor p)
        {
            float x = W - 430, y = H - 60;
            for (int i = p.weapons.Count - 1; i >= 0; i--)
            {
                var w = p.weapons[i];
                bool sel = i == p.cur;
                Color rc = Weapons.RarityColors[w.rarity];
                Box(new Rect(x, y - 4, 410, sel ? 50 : 32), new Color(rc.r * 0.3f, rc.g * 0.3f, rc.b * 0.3f, sel ? 0.8f : 0.45f));
                Box(new Rect(x, y - 4, 6, sel ? 50 : 32), rc);
                string ammo = w.def.taser ? w.mag + " / inf" : w.mag + " / " + w.reserve;
                if (w.Reloading) ammo = "RELOADING";
                Text(new Rect(x + 14, y - 2, 280, 44), (i + 1) + "  " + w.def.name, sel ? 24 : 18, sel ? Color.white : new Color(0.8f, 0.8f, 0.8f), TextAnchor.MiddleLeft, sel);
                Text(new Rect(x + 230, y - 2, 170, 44), ammo, sel ? 26 : 18, Color.white, TextAnchor.MiddleRight, sel);
                y -= sel ? 56 : 38;
            }
            if (p.vehicle != null)
                Text(new Rect(W - 430, y - 10, 410, 40), Mathf.RoundToInt(Mathf.Abs(p.vehicle.speed) * 3.6f) + " km/h    car " + Mathf.CeilToInt(p.vehicle.hp) + " HP    [E] exit", 22, Color.white, TextAnchor.MiddleRight, true);
        }

        void DrawCrosshair(Actor p)
        {
            var pc = PlayerController.I;
            if (pc == null || p.dead || shopOpen || ledgerOpen) return;
            float cx = W / 2f, cy = H / 2f;
            if (p.vehicle == null)
            {
                Color c = pc.buildMode ? new Color(0.3f, 0.8f, 1f) : Color.white;
                float gap = pc.aiming ? 5 : 10;
                Box(new Rect(cx - gap - 12, cy - 1, 12, 3), c);
                Box(new Rect(cx + gap, cy - 1, 12, 3), c);
                Box(new Rect(cx - 1, cy - gap - 12, 3, 12), c);
                Box(new Rect(cx - 1, cy + gap, 3, 12), c);
                Box(new Rect(cx - 1, cy - 1, 3, 3), c);
                if (pc.hitMarker > 0)
                {
                    for (int i = 0; i < 4; i++)
                    {
                        float dx = (i % 2 == 0 ? -1 : 1), dy = (i < 2 ? -1 : 1);
                        for (int k = 0; k < 4; k++) Box(new Rect(cx + dx * (14 + k * 3) - 1.5f, cy + dy * (14 + k * 3) - 1.5f, 4, 4), Color.red);
                    }
                }
            }
            if (pc.buildMode)
                Text(new Rect(0, cy + 60, W, 30), "BUILD: " + (pc.buildKind == 0 ? "WALL" : "RAMP") + "   LMB place (" + p.mats + " mats)   R switch   RMB exit", 22, new Color(0.3f, 0.8f, 1f), TextAnchor.MiddleCenter, true);
            else if (pc.hack == null && pc.hackCandidate != null)
                Text(new Rect(0, cy + 40, W, 30), "[Q] HACK  " + pc.hackCandidate.HackName, 24, World.HackColor, TextAnchor.MiddleCenter, true);
            else if (pc.hack == null && p.hackCooldown > 0)
                Text(new Rect(0, cy + 40, W, 30), "device recharging " + p.hackCooldown.ToString("0.0"), 18, Color.gray, TextAnchor.MiddleCenter);

            if (!string.IsNullOrEmpty(prompt))
            {
                Text(new Rect(0, cy + 110, W, 36), prompt, 28, Color.white, TextAnchor.MiddleCenter, true);
                if (pc.holdProgress > 0) Bar(new Rect(cx - 150, cy + 150, 300, 16), pc.holdProgress, World.CoinColor, new Color(0, 0, 0, 0.6f));
            }
        }

        // ------------------------------------------------------------------ hacking

        static readonly string[] Arrow = { "^", ">", "v", "<" };
        static readonly string[] ArrowName = { "UP", "RIGHT", "DOWN", "LEFT" };

        void DrawHack(Actor p)
        {
            var pc = PlayerController.I;
            if (pc != null && pc.hack != null)
            {
                var h = pc.hack;
                float w = 120f * h.seq.Length + 60f, x = W / 2f - w / 2f, y = H * 0.62f;
                Box(new Rect(x, y, w, 220), new Color(0, 0.08f, 0.06f, 0.88f));
                Box(new Rect(x, y, w, 4), World.HackColor);
                Text(new Rect(x, y + 10, w, 30), "BREACHING  " + h.target.HackName, 24, World.HackColor, TextAnchor.MiddleCenter, true);
                for (int i = 0; i < h.seq.Length; i++)
                {
                    Rect cell = new Rect(x + 30 + i * 120, y + 52, 110, 110);
                    bool done = i < h.index, now = i == h.index;
                    Box(cell, done ? new Color(0.1f, 0.6f, 0.4f, 0.9f) : (now ? new Color(0.9f, 0.8f, 0.2f, 0.9f) : new Color(0.15f, 0.2f, 0.2f, 0.9f)));
                    Text(new Rect(cell.x, cell.y, cell.width, 80), Arrow[h.seq[i]], 64, now ? Color.black : Color.white, TextAnchor.MiddleCenter, true);
                    Text(new Rect(cell.x, cell.y + 78, cell.width, 28), ArrowName[h.seq[i]], 18, now ? Color.black : Color.white, TextAnchor.MiddleCenter, true);
                }
                Bar(new Rect(x + 30, y + 174, w - 60, 16), h.timeLeft / h.total, h.timeLeft < 2f ? Color.red : World.HackColor, new Color(0, 0, 0, 0.7f));
                Text(new Rect(x, y + 192, w, 24), "Type the ARROW KEYS in order.  Stay in range and in sight.  Q cancels.", 17, Color.gray, TextAnchor.MiddleCenter);
            }

            if (p.hackedBy != null && !p.dead)
            {
                bool blink = Mathf.Repeat(Time.time * 4f, 1f) < 0.6f;
                float y = 190;
                Box(new Rect(W / 2 - 380, y, 760, 74), new Color(0.4f, 0, 0, blink ? 0.85f : 0.6f));
                Text(new Rect(W / 2 - 380, y + 4, 760, 34), "INTRUSION: " + p.hackedBy.displayName + " is hacking your wallet!", 26, Color.white, TextAnchor.MiddleCenter, true);
                Bar(new Rect(W / 2 - 340, y + 42, 680, 12), p.hackedProgress, Color.red, new Color(0, 0, 0, 0.7f));
                Text(new Rect(W / 2 - 380, y + 52, 760, 22), "break line of sight, get out of range, or take them down", 16, Color.white, TextAnchor.MiddleCenter);
            }
            if (p.jamTimer > 0 && !p.dead)
                Text(new Rect(0, H / 2 - 120, W, 30), "WEAPONS JAMMED " + p.jamTimer.ToString("0.0") + "s", 26, Color.red, TextAnchor.MiddleCenter, true);
        }

        void DrawMessages(Actor p)
        {
            if (banner != null && Time.time < banner.until)
            {
                float a = Mathf.Clamp01(banner.until - Time.time);
                Box(new Rect(0, 124, W, 58), new Color(0, 0, 0, 0.5f * a));
                Text(new Rect(0, 124, W, 58), banner.text, 38, new Color(banner.color.r, banner.color.g, banner.color.b, a), TextAnchor.MiddleCenter, true);
            }
            for (int i = toasts.Count - 1; i >= 0; i--) if (Time.time > toasts[i].until) toasts.RemoveAt(i);
            float y = H - 330;
            for (int i = toasts.Count - 1; i >= 0; i--)
            {
                Text(new Rect(0, y, W, 28), toasts[i].text, 22, toasts[i].color, TextAnchor.MiddleCenter, true);
                y -= 28;
            }
            if (p.dead)
            {
                Box(new Rect(0, H / 2 - 70, W, 140), new Color(0, 0, 0, 0.55f));
                Text(new Rect(0, H / 2 - 60, W, 60), p.jailed ? "IN CUSTODY" : "DOWN", 54, p.jailed ? World.CopColor : Color.red, TextAnchor.MiddleCenter, true);
                Text(new Rect(0, H / 2 + 10, W, 40), "Back in " + Mathf.CeilToInt(Mathf.Max(0, p.respawnTimer)) + "...", 28, Color.white, TextAnchor.MiddleCenter);
            }
            else if (p.invulnTimer > 0)
                Text(new Rect(0, H / 2 + 200, W, 26), "spawn protection " + p.invulnTimer.ToString("0.0"), 18, Color.cyan, TextAnchor.MiddleCenter);
        }

        void DrawDamage(Actor p)
        {
            float since = Time.time - p.lastHitTime;
            if (since < 0.6f && !p.dead)
            {
                float a = (0.6f - since) * 0.6f;
                Color c = new Color(1, 0, 0, a);
                Box(new Rect(0, 0, W, 26), c);
                Box(new Rect(0, H - 26, W, 26), c);
                Box(new Rect(0, 0, 26, H), c);
                Box(new Rect(W - 26, 0, 26, H), c);
            }
            if (glitch > 0)
            {
                // Scrambled screen after your wallet gets breached.
                for (int i = 0; i < 14; i++)
                {
                    float y = UnityEngine.Random.value * H;
                    Box(new Rect(UnityEngine.Random.value * W * 0.5f, y, W * UnityEngine.Random.Range(0.2f, 0.7f), UnityEngine.Random.Range(4f, 26f)),
                        i % 2 == 0 ? new Color(0, 1, 0.8f, 0.35f) : new Color(1, 0, 0.6f, 0.35f));
                }
            }
        }

        // ------------------------------------------------------------------ world-space tags

        void DrawWorldTags(GameManager gm, Actor p, float s)
        {
            var cam = gm.cam;
            if (cam == null) return;
            foreach (var a in World.Actors)
            {
                if (a == p || a.dead) continue;
                bool mate = a.team == p.team;
                if (!mate && a.revealTimer <= 0) continue;
                Tag(cam, s, a.transform.position + Vector3.up * 2.25f, mate ? a.displayName : "SPOTTED " + a.displayName, mate ? World.TeamColor(a.team) : Color.red, 16, 90f);
            }
            var city = City.I;
            Tag(cam, s, city.bankCenter + Vector3.up * 9f, "CRYPTO VAULT", World.CoinColor, 18, 600f);
            Tag(cam, s, city.stationCenter + Vector3.up * 9f, "POLICE STATION", World.CopColor, 18, 600f);
            Tag(cam, s, city.hideoutCenter + Vector3.up * 9f, "HIDEOUT", World.RobberColor, 18, 600f);
            if (Raids.I.crate != null) Tag(cam, s, Raids.I.crate.transform.position + Vector3.up * 3f, "SUPPLY DROP", new Color(0.4f, 0.75f, 1f), 18, 600f);
            foreach (var l in Raids.I.loot)
                if (l.state == Loot.S.Dropped) Tag(cam, s, l.transform.position + Vector3.up, "COLD WALLET", World.CoinColor, 16, 120f);
        }

        void Tag(Camera cam, float s, Vector3 world, string text, Color c, int size, float maxDist)
        {
            Vector3 sp = cam.WorldToScreenPoint(world);
            if (sp.z <= 0.5f || sp.z > maxDist) return;
            float x = sp.x / s, y = (Screen.height - sp.y) / s;
            if (x < 0 || x > W || y < 0 || y > H) return;
            Text(new Rect(x - 200, y - 14, 400, 28), text + "  " + Mathf.RoundToInt(sp.z) + "m", size, c, TextAnchor.MiddleCenter, true);
        }

        // ------------------------------------------------------------------ scoreboard

        void DrawScoreboard(GameManager gm)
        {
            Rect r = new Rect(W / 2 - 520, 200, 1040, 440);
            Box(r, new Color(0, 0, 0, 0.8f));
            DrawScoreTable(new Rect(r.x, r.y + 10, r.width, r.height - 20));
        }

        void DrawScoreTable(Rect r)
        {
            for (int t = 0; t < 2; t++)
            {
                float x = r.x + 20 + t * (r.width / 2f), y = r.y + 6;
                Team team = (Team)t;
                Text(new Rect(x, y, 480, 30), World.TeamName(team) + "   " + Spc(Economy.TeamScore[t]), 24, World.TeamColor(team), TextAnchor.UpperLeft, true);
                y += 34;
                Text(new Rect(x, y, 480, 22), "NAME                      K    D   HACK    WALLET", 15, Color.gray);
                y += 24;
                foreach (var a in World.Actors)
                {
                    if (a.team != team) continue;
                    Color c = a.isPlayer ? World.CoinColor : Color.white;
                    Text(new Rect(x, y, 200, 26), a.displayName + (a.team == Team.Robbers && a.wanted > 0 ? "  " + new string('*', a.wanted) : ""), 19, c, TextAnchor.UpperLeft, a.isPlayer);
                    Text(new Rect(x + 190, y, 50, 26), a.kills.ToString(), 19, c, TextAnchor.UpperRight);
                    Text(new Rect(x + 235, y, 50, 26), a.deaths.ToString(), 19, c, TextAnchor.UpperRight);
                    Text(new Rect(x + 290, y, 50, 26), a.hacks.ToString(), 19, c, TextAnchor.UpperRight);
                    Text(new Rect(x + 340, y, 130, 26), a.spc.ToString("0.0"), 19, c, TextAnchor.UpperRight);
                    y += 28;
                }
            }
        }

        // ------------------------------------------------------------------ shop

        static void BuildShop()
        {
            shop = new List<ShopItem>();
            foreach (var def in Weapons.Lootable)
            {
                var d = def;
                shop.Add(new ShopItem
                {
                    name = d.name, usd = d.priceUsd,
                    desc = d.damage + " dmg" + (d.pellets > 1 ? " x" + d.pellets : "") + ", " + d.mag + " rounds" + (d.auto ? ", full auto" : ""),
                    blocked = a => { foreach (var w in a.weapons) if (w.def == d) return "OWNED"; return a.weapons.Count >= 6 ? "FULL" : null; },
                    apply = a => { a.GiveWeapon(d, 0); a.Select(a.weapons.Count - 1); }
                });
            }
            shop.Add(new ShopItem { name = "Ammo crate", usd = 200, desc = "Refill reserve ammo for every weapon",
                blocked = a => null, apply = a => { foreach (var w in a.weapons) w.reserve = Mathf.Max(w.reserve, w.def.mag * 5); } });
            shop.Add(new ShopItem { name = "Rarity upgrade", usd = 1500, desc = "+15% damage on the weapon in your hands",
                blocked = a => a.Weapon == null || a.Weapon.def.taser ? "N/A" : (a.Weapon.rarity >= 3 ? "MAX" : null),
                apply = a => { a.Weapon.rarity++; a.RefreshGunModel(); } });
            shop.Add(new ShopItem { name = "Shield cell", usd = 400, desc = "+50 shield",
                blocked = a => a.shield >= 100 ? "FULL" : null, apply = a => a.shield = Mathf.Min(100, a.shield + 50) });
            shop.Add(new ShopItem { name = "Medkit", usd = 300, desc = "Heal 60 HP with H",
                blocked = a => a.medkits >= 5 ? "MAX" : null, apply = a => a.medkits++ });
            shop.Add(new ShopItem { name = "Build materials x10", usd = 250, desc = "Walls and ramps (G)",
                blocked = a => null, apply = a => a.mats += 10 });
            shop.Add(new ShopItem { name = "Firewall x2", usd = 500, desc = "Blocks the next 2 wallet hacks and backfires on the hacker",
                blocked = a => a.firewall >= 4 ? "MAX" : null, apply = a => a.firewall += 2 });
            shop.Add(new ShopItem { name = "Signal booster", usd = 800, desc = "Hacking device range +8m",
                blocked = a => a.hackRangeLvl >= 3 ? "MAX" : null, apply = a => a.hackRangeLvl++ });
            shop.Add(new ShopItem { name = "Decryptor chip", usd = 900, desc = "Every breach code is one key shorter",
                blocked = a => a.hackSpeedLvl >= 2 ? "MAX" : null, apply = a => a.hackSpeedLvl++ });
        }

        void DrawShop(Actor p)
        {
            if (shop == null) BuildShop();
            Rect r = new Rect(W / 2 - 480, 150, 960, 780);
            Box(r, new Color(0.04f, 0.05f, 0.08f, 0.94f));
            Box(new Rect(r.x, r.y, r.width, 5), World.CoinColor);
            Text(new Rect(r.x + 24, r.y + 14, 600, 40), p.team == Team.Cops ? "POLICE REQUISITION" : "DARK-WEB MARKET", 32, World.CoinColor, TextAnchor.UpperLeft, true);
            Text(new Rect(r.x + 24, r.y + 56, 900, 28), "Wallet " + Spc(p.spc) + "    1 SPC = $" + Economy.Price.ToString("0.00") + "    Prices are in USD - SPC cost moves with the market.", 19, Color.white);
            float y = r.y + 100;
            foreach (var item in shop)
            {
                float cost = Economy.UsdToSpc(item.usd);
                string why = item.blocked(p);
                bool afford = p.spc >= cost;
                Box(new Rect(r.x + 20, y, r.width - 40, 54), new Color(1, 1, 1, 0.05f));
                Text(new Rect(r.x + 32, y + 2, 420, 28), item.name, 22, Color.white, TextAnchor.UpperLeft, true);
                Text(new Rect(r.x + 32, y + 28, 560, 24), item.desc, 16, Color.gray);
                Text(new Rect(r.x + 560, y, 200, 54), "$" + item.usd.ToString("0") + "  =  " + cost.ToString("0.00") + " SPC", 19, afford ? World.CoinColor : new Color(1f, 0.4f, 0.35f), TextAnchor.MiddleRight, true);
                GUI.enabled = why == null && afford;
                if (Button(new Rect(r.x + r.width - 180, y + 7, 150, 40), why ?? (afford ? "BUY" : "TOO POOR"), 18))
                {
                    if (Economy.Spend(p, cost, "Shop: " + item.name))
                    {
                        item.apply(p);
                        Sfx.Play2D("coin");
                        Toast("Bought " + item.name, World.CoinColor);
                    }
                }
                GUI.enabled = true;
                y += 60;
            }
            Text(new Rect(r.x, r.yMax - 34, r.width, 26), "B or Esc to close", 17, Color.gray, TextAnchor.MiddleCenter);
        }

        // ------------------------------------------------------------------ block explorer

        void DrawLedger(Actor p)
        {
            Rect r = new Rect(W / 2 - 560, 130, 1120, 820);
            Box(r, new Color(0.02f, 0.05f, 0.05f, 0.95f));
            Box(new Rect(r.x, r.y, r.width, 5), World.HackColor);
            Text(new Rect(r.x + 24, r.y + 14, 800, 40), "SPECTRECOIN BLOCK EXPLORER", 32, World.HackColor, TextAnchor.UpperLeft, true);
            Text(new Rect(r.x + 24, r.y + 56, 1000, 26), "Height " + Economy.Chain[Economy.Chain.Count - 1].index + "    mempool " + Economy.Pending.Count + " tx    every payment, theft and seizure in the match is mined into a SHA-256 block", 18, Color.white);
            float y = r.y + 96;
            for (int i = Economy.Chain.Count - 1; i >= 0 && y < r.yMax - 80; i--)
            {
                var b = Economy.Chain[i];
                Box(new Rect(r.x + 20, y, r.width - 40, 30), new Color(0.2f, 1f, 0.75f, 0.12f));
                Text(new Rect(r.x + 30, y + 2, r.width - 60, 26),
                    "BLOCK #" + b.index + "   " + b.hash.Substring(0, 20) + "...   prev " + b.prev.Substring(0, 10) + "...   nonce " + b.nonce + "   miner " + b.miner + "   " + b.txs.Count + " tx",
                    17, World.HackColor, TextAnchor.MiddleLeft, true);
                y += 34;
                int shown = 0;
                for (int k = b.txs.Count - 1; k >= 0 && shown < 5 && y < r.yMax - 60; k--, shown++)
                {
                    var t = b.txs[k];
                    bool mine = t.from == p.displayName || t.to == p.displayName;
                    Text(new Rect(r.x + 50, y, r.width - 100, 22),
                        t.from + "  ->  " + t.to + "     " + t.amount.ToString("0.00") + " SPC     " + t.memo, 16, mine ? World.CoinColor : new Color(0.8f, 0.85f, 0.85f));
                    y += 22;
                }
                if (b.txs.Count > shown && shown > 0) { Text(new Rect(r.x + 50, y, 400, 20), "... +" + (b.txs.Count - shown) + " more", 14, Color.gray); y += 20; }
                y += 8;
            }
            Text(new Rect(r.x, r.yMax - 34, r.width, 26), "L or Esc to close", 17, Color.gray, TextAnchor.MiddleCenter);
        }
    }
}
