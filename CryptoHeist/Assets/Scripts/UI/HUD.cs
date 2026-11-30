using System;
using System.Collections.Generic;
using UnityEngine;

namespace CryptoHeist
{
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

        static GUIStyle label, button, field;
        public static string playerName = "Player", joinAddress = "127.0.0.1", menuError = "";
        static Team joinTeam = Team.Robbers;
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

        /// <summary>Kill-feed line for everyone in the match.</summary>
        public static void Feed(string text, Color c)
        {
            FeedLocal(text, c);
            Net.TextFeed(text, c);
        }

        public static void FeedLocal(string text, Color c)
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

        /// <summary>Big centre-screen announcement for everyone in the match.</summary>
        public static void Banner(string text, Color c)
        {
            BannerLocal(text, c);
            Net.TextBanner(text, c);
        }

        public static void BannerLocal(string text, Color c)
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
                field = new GUIStyle(GUI.skin.textField) { fontSize = 24, alignment = TextAnchor.MiddleLeft };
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
            Box(new Rect(0, 0, W, H), new Color(0.02f, 0.03f, 0.06f, 0.6f));
            Text(new Rect(0, 60, W, 120), "CRYPTO HEIST", 104, World.CoinColor, TextAnchor.MiddleCenter, true);
            Text(new Rect(0, 178, W, 44), "COPS  vs  ROBBERS   -   online 6v6, hack wallets, build a base, mine SpectreCoin", 28, Color.white, TextAnchor.MiddleCenter);
            float cx = W / 2f;

            if (Net.Connecting || Net.IsClient)
            {
                Text(new Rect(0, 400, W, 50), Net.status, 34, World.HackColor, TextAnchor.MiddleCenter, true);
                if (Button(new Rect(cx - 150, 480, 300, 60), "CANCEL")) { Net.Stop(); Net.status = ""; }
                return;
            }

            Text(new Rect(cx - 430, 246, 160, 44), "Your name", 24, Color.white, TextAnchor.MiddleLeft);
            playerName = GUI.TextField(new Rect(cx - 270, 246, 300, 44), playerName, 16, field);

            // Host / single player.
            Box(new Rect(cx - 450, 306, 900, 196), new Color(1, 1, 1, 0.05f));
            Text(new Rect(cx - 430, 312, 860, 30), "START A GAME   (friends can join you at any time - bots fill the empty slots)", 20, World.CoinColor, TextAnchor.MiddleLeft, true);
            GUI.backgroundColor = World.CopColor;
            if (Button(new Rect(cx - 430, 350, 420, 96), "PLAY AS COP\ntase, arrest, raid their bases", 24)) gm.StartMatch(Team.Cops);
            GUI.backgroundColor = World.RobberColor;
            if (Button(new Rect(cx + 10, 350, 420, 96), "PLAY AS ROBBER\nskim wallets, crack the vault", 24)) gm.StartMatch(Team.Robbers);
            GUI.backgroundColor = Color.white;
            string[] diff = { "EASY", "NORMAL", "HARD" };
            if (Button(new Rect(cx - 150, 454, 300, 40), "Bot difficulty: " + diff[gm.difficulty], 19)) gm.difficulty = (gm.difficulty + 1) % 3;

            // Join.
            Box(new Rect(cx - 450, 514, 900, 112), new Color(1, 1, 1, 0.05f));
            Text(new Rect(cx - 430, 520, 860, 30), "JOIN A FRIEND   (type the host's IP address - port " + Net.Port + ")", 20, World.HackColor, TextAnchor.MiddleLeft, true);
            joinAddress = GUI.TextField(new Rect(cx - 430, 560, 330, 50), joinAddress, 64, field);
            GUI.backgroundColor = World.TeamColor(joinTeam);
            if (Button(new Rect(cx - 90, 560, 220, 50), "Team: " + World.TeamName(joinTeam), 20)) joinTeam = World.Other(joinTeam);
            GUI.backgroundColor = Color.white;
            if (Button(new Rect(cx + 140, 560, 290, 50), "JOIN GAME", 24)) { menuError = ""; Net.Connect(joinAddress, CleanName(), joinTeam); }

            string note = menuError.Length > 0 ? menuError : Net.status;
            if (note.Length > 0) Text(new Rect(0, 632, W, 30), note, 21, new Color(1f, 0.55f, 0.4f), TextAnchor.MiddleCenter, true);

            string[] lines =
            {
                "WASD move   Shift sprint   Space jump   LMB fire   RMB zoom   R reload   1-9 / wheel weapons   H medkit",
                "Q  HACKING DEVICE - get within 10 m of an enemy and HOLD LMB to skim 25% of their wallet. Also drains rigs, ATMs, door locks, turrets",
                "E  ROB STORES - walk into a Mini-Mart, Pawn shop or Jewelry store and hold E at the register      G  BUILD walls, doors, rigs, turrets",
                "B  SHOP - guns, C4, rockets, GPUs, rig and turret kits, hacking upgrades (USD prices, paid in SPC)      E interact / drive / arrest",
                "L  blockchain explorer      Tab  scoreboard      Esc  pause",
                "Buy a rig kit and GPUs, wall them in, and collect what they mine. Raid enemy bases with C4, rockets or a hacked door lock.",
            };
            for (int i = 0; i < lines.Length; i++)
                Text(new Rect(0, 678 + i * 36, W, 34), lines[i], 21, i == 1 ? World.HackColor : (i == 5 ? World.CoinColor : new Color(0.85f, 0.88f, 0.95f)), TextAnchor.MiddleCenter);
            Text(new Rect(0, H - 150, W, 28), "Internet play: the host forwards TCP port " + Net.Port + " on their router, or everyone joins the same VPN (Tailscale, ZeroTier, Hamachi).", 18, Color.gray, TextAnchor.MiddleCenter);
            Text(new Rect(0, H - 50, W, 28), "SPC is a simulated in-game currency. No real crypto, wallets or blockchains are involved.", 17, Color.gray, TextAnchor.MiddleCenter);
        }

        public static string CleanName()
        {
            string n = (playerName ?? "").Trim();
            return n.Length == 0 ? "Player" : n;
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
            if (Net.IsClient)
            {
                Text(new Rect(0, 880, W, 30), "Waiting for the host to start the next match...", 22, Color.white, TextAnchor.MiddleCenter);
                if (Button(new Rect(W / 2 - 150, 920, 300, 60), "LEAVE")) gm.QuitToMenu();
            }
            else
            {
                if (Button(new Rect(W / 2 - 330, 900, 320, 70), "PLAY AGAIN")) gm.PlayAgain();
                if (Button(new Rect(W / 2 + 10, 900, 320, 70), "QUIT TO MENU")) gm.QuitToMenu();
            }
        }

        void DrawPause(GameManager gm)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Box(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.6f));
            Text(new Rect(0, 300, W, 90), Net.mode == Net.Mode.Offline || (Net.IsHost && Net.RemotePlayers == 0) ? "PAUSED" : "MENU (the match keeps running)", 70, Color.white, TextAnchor.MiddleCenter, true);
            if (Button(new Rect(W / 2 - 170, 450, 340, 70), "RESUME")) gm.SetPaused(false);
            if (Button(new Rect(W / 2 - 170, 540, 340, 70), Net.IsClient ? "LEAVE GAME" : "QUIT TO MENU")) gm.QuitToMenu();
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
            Text(new Rect(cx - 80, 14, 160, 60), Raids.Clock(gm.timeLeft), 44, gm.timeLeft < 60 ? new Color(1f, 0.5f, 0.3f) : Color.white, TextAnchor.MiddleCenter, true);
            Text(new Rect(0, 82, W, 30), Raids.I.Objective(p.team), 22, new Color(1f, 0.95f, 0.8f), TextAnchor.MiddleCenter, true);

            if (Net.IsHost)
                Text(new Rect(20, 146, 900, 24), "HOSTING  " + (Net.hostAddresses.Length > 0 ? "IP " + Net.hostAddresses + "  " : "") + "port " + Net.Port + "   players online: " + (Net.RemotePlayers + 1), 17, World.HackColor);
            else if (Net.IsClient)
                Text(new Rect(20, 146, 900, 24), "ONLINE - connected to host", 17, World.HackColor);
            else if (Net.status.Length > 0)
                Text(new Rect(20, 146, 900, 24), Net.status, 17, Color.gray);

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
            foreach (var d2 in city.dealers) Dot(r, d2, 6, new Color(1f, 0.45f, 0.2f));
            foreach (var st in city.stores)
                if (st.Alarm) { if (Mathf.Repeat(Time.time * 2f, 1f) < 0.5f) Dot(r, st.transform.position, 12, Color.red); }
                else Dot(r, st.transform.position, 7, st.Ready ? new Color(1f, 0.4f, 0.9f) : new Color(0.4f, 0.25f, 0.4f));
            foreach (var rig in World.Rigs) if (rig.team == p.team) Dot(r, rig.transform.position, 6, Color.green);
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

            // Player marker with a heading tail.
            Vector3 pos = p.transform.position;
            Vector3 fwd = Quaternion.Euler(0, p.vehicle != null ? p.vehicle.transform.eulerAngles.y : p.yaw, 0) * Vector3.forward;
            for (int i = 1; i <= 4; i++) Dot(r, pos + fwd * i * 5f, 3, Color.white);
            Dot(r, pos, 9, Color.white);

            Text(new Rect(r.x, r.yMax + 6, r.width, 22), "gold VAULT  blue STATION  red HIDEOUT  pink STORE  orange DEALER", 15, Color.gray, TextAnchor.UpperCenter);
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

            Box(new Rect(x - 8, y - 76, 420, 30), new Color(0, 0, 0, 0.4f));
            Text(new Rect(x, y - 74, 400, 24), "GPUs " + p.gpus + "    Rig kits " + p.rigKits + "    Turret kits " + p.turretKits + "    Skim " + Mathf.RoundToInt(p.StealPct * 100f) + "%", 18, World.HackColor);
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
            if (p.CarriedCount > 0)
                Text(new Rect(0, H - 250, W, 34), "CARRYING " + p.CarriedCount + " COLD WALLET" + (p.CarriedCount > 1 ? "S" : "") + " - deliver to the HIDEOUT stash server", 26, World.CoinColor, TextAnchor.MiddleCenter, true);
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
                if (w.def.hack) ammo = p.hackCooldown > 0 ? p.hackCooldown.ToString("0.0") + "s" : "READY";
                else if (w.def.c4) ammo = "x " + w.mag;
                else if (w.Reloading) ammo = "RELOADING";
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
            {
                int k = pc.buildKind;
                string have = k == BuildPiece.RigKit ? p.rigKits + " kits" : (k == BuildPiece.TurretKit ? p.turretKits + " kits" : BuildPiece.Cost[k] + " of your " + p.mats + " mats");
                Text(new Rect(0, cy + 60, W, 30), "BUILD: " + BuildPiece.Names[k] + "  (" + have + ")    LMB place    wheel / R next piece    RMB exit", 22, new Color(0.3f, 0.8f, 1f), TextAnchor.MiddleCenter, true);
            }

            if (!string.IsNullOrEmpty(prompt))
            {
                Text(new Rect(0, cy + 110, W, 36), prompt, 28, Color.white, TextAnchor.MiddleCenter, true);
                if (pc.holdProgress > 0) Bar(new Rect(cx - 150, cy + 150, 300, 16), pc.holdProgress, World.CoinColor, new Color(0, 0, 0, 0.6f));
            }
        }

        // ------------------------------------------------------------------ hacking

        void DrawHack(Actor p)
        {
            var pc = PlayerController.I;
            var held = p.Weapon;
            if (pc != null && held != null && held.def.hack && !p.dead && !pc.buildMode && p.vehicle == null)
            {
                float cx = W / 2f, y = H / 2f + 44f;
                if (pc.linkTarget != null)
                {
                    Text(new Rect(0, y, W, 30), "LINKING  " + pc.linkTarget.HackName, 24, World.HackColor, TextAnchor.MiddleCenter, true);
                    Bar(new Rect(cx - 220, y + 36, 440, 20), pc.linkProgress, World.HackColor, new Color(0, 0, 0, 0.7f));
                    Text(new Rect(0, y + 60, W, 24), "keep holding - stay close and in sight", 17, Color.gray, TextAnchor.MiddleCenter);
                }
                else if (p.hackCooldown > 0)
                    Text(new Rect(0, y, W, 28), "device recharging " + p.hackCooldown.ToString("0.0") + "s", 20, Color.gray, TextAnchor.MiddleCenter);
                else if (pc.hackCandidate != null)
                {
                    bool wallet = pc.hackCandidate is Actor;
                    Text(new Rect(0, y, W, 30), "[HOLD LMB]  " + (wallet ? "SKIM " + Mathf.RoundToInt(p.StealPct * 100f) + "% of " : "HACK ") + pc.hackCandidate.HackName, 24, World.HackColor, TextAnchor.MiddleCenter, true);
                }
                else
                    Text(new Rect(0, y, W, 28), "HACKING DEVICE - get within " + Mathf.RoundToInt(p.HackRange) + " m of an enemy, rig, ATM, door lock or turret", 19, Color.gray, TextAnchor.MiddleCenter);
            }

            if (p.hackedBy != null && !p.dead)
            {
                bool blink = Mathf.Repeat(Time.time * 4f, 1f) < 0.6f;
                float y = 190;
                Box(new Rect(W / 2 - 380, y, 760, 74), new Color(0.4f, 0, 0, blink ? 0.85f : 0.6f));
                Text(new Rect(W / 2 - 380, y + 4, 760, 34), "INTRUSION: " + p.hackedBy.displayName + " is skimming your wallet!", 26, Color.white, TextAnchor.MiddleCenter, true);
                Bar(new Rect(W / 2 - 340, y + 42, 680, 12), p.hackedProgress, Color.red, new Color(0, 0, 0, 0.7f));
                Text(new Rect(W / 2 - 380, y + 52, 760, 22), "get more than " + Mathf.RoundToInt(p.hackedBy.HackRange) + " m away, break line of sight, or take them down", 16, Color.white, TextAnchor.MiddleCenter);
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
            foreach (var rig in World.Rigs)
            {
                if (rig.team == p.team) Tag(cam, s, rig.transform.position + Vector3.up * 2f, "RIG " + rig.gpus + "/" + PlayerRig.MaxGpus + "  " + rig.stored.ToString("0.0") + " SPC", Color.green, 16, 70f);
                else Tag(cam, s, rig.transform.position + Vector3.up * 2f, "ENEMY RIG  " + rig.stored.ToString("0.0") + " SPC", Color.red, 16, 22f);
            }
            var city = City.I;
            Tag(cam, s, city.bankCenter + Vector3.up * 9f, "CRYPTO VAULT", World.CoinColor, 18, 600f);
            Tag(cam, s, city.stationCenter + Vector3.up * 9f, "POLICE STATION", World.CopColor, 18, 600f);
            Tag(cam, s, city.hideoutCenter + Vector3.up * 9f, "HIDEOUT", World.RobberColor, 18, 600f);
            if (Raids.I.crate != null) Tag(cam, s, Raids.I.crate.transform.position + Vector3.up * 3f, "SUPPLY DROP", new Color(0.4f, 0.75f, 1f), 18, 600f);
            foreach (var st in city.stores)
            {
                if (st.Alarm) Tag(cam, s, st.transform.position + Vector3.up * 6.5f, "ROBBERY - " + st.Label, Color.red, 18, 400f);
                else if (p.team == Team.Robbers && st.Ready) Tag(cam, s, st.transform.position + Vector3.up * 6.5f, "ROB: " + st.Label, new Color(1f, 0.5f, 0.95f), 16, 90f);
            }
            foreach (var dp in city.dealers) Tag(cam, s, dp + Vector3.up * 3.2f, "ARMS DEALER", new Color(1f, 0.45f, 0.2f), 16, 90f);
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

        void DrawShop(Actor p)
        {
            var items = Shop.Items;
            Rect r = new Rect(W / 2 - 560, 60, 1120, 130 + items.Count * 42);
            Box(r, new Color(0.04f, 0.05f, 0.08f, 0.95f));
            Box(new Rect(r.x, r.y, r.width, 5), World.CoinColor);
            Text(new Rect(r.x + 24, r.y + 12, 600, 40), p.team == Team.Cops ? "POLICE REQUISITION" : "DARK-WEB MARKET", 30, World.CoinColor, TextAnchor.UpperLeft, true);
            Text(new Rect(r.x + 24, r.y + 52, 1000, 28), "Wallet " + Spc(p.spc) + "    1 SPC = $" + Economy.Price.ToString("0.00") + "    Prices are in USD - the SPC cost moves with the market.", 19, Color.white);
            float y = r.y + 92;
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                float cost = Economy.UsdToSpc(item.usd);
                string why = item.blocked(p);
                bool afford = p.spc >= cost;
                Box(new Rect(r.x + 20, y, r.width - 40, 38), new Color(1, 1, 1, i % 2 == 0 ? 0.06f : 0.03f));
                Text(new Rect(r.x + 32, y, 260, 38), item.name, 20, Color.white, TextAnchor.MiddleLeft, true);
                Text(new Rect(r.x + 290, y, 420, 38), item.desc, 15, Color.gray, TextAnchor.MiddleLeft);
                Text(new Rect(r.x + 700, y, 230, 38), "$" + item.usd.ToString("0") + " = " + cost.ToString("0.00") + " SPC", 18, afford ? World.CoinColor : new Color(1f, 0.4f, 0.35f), TextAnchor.MiddleRight, true);
                GUI.enabled = why == null && afford;
                if (Button(new Rect(r.x + r.width - 170, y + 3, 140, 32), why ?? (afford ? "BUY" : "TOO POOR"), 16)) Net.DoBuy(p, i);
                GUI.enabled = true;
                y += 42;
            }
            Text(new Rect(r.x, r.yMax - 32, r.width, 26), "B or Esc to close", 17, Color.gray, TextAnchor.MiddleCenter);
        }

        // ------------------------------------------------------------------ block explorer

        void DrawLedger(Actor p)
        {
            Rect r = new Rect(W / 2 - 560, 130, 1120, 820);
            Box(r, new Color(0.02f, 0.05f, 0.05f, 0.95f));
            Box(new Rect(r.x, r.y, r.width, 5), World.HackColor);
            Text(new Rect(r.x + 24, r.y + 14, 800, 40), "SPECTRECOIN BLOCK EXPLORER", 32, World.HackColor, TextAnchor.UpperLeft, true);
            Text(new Rect(r.x + 24, r.y + 56, 1000, 26), "Height " + Economy.Chain[Economy.Chain.Count - 1].index + "    mempool " + (Net.IsClient ? Economy.NetPending : Economy.Pending.Count) + " tx    every payment, theft and seizure in the match is mined into a SHA-256 block", 18, Color.white);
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
