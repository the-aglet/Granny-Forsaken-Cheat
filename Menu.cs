using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Il2Cpp;
using UnityEngine;

namespace GrannyCheat
{
    public partial class Cheat
    {
        static Cheat instance;
        bool menuOpen, itemsTab, grannyTab, god, stamina, noFall, freeze, itemEsp, noTraps;
        bool pausedController, pausedInteraction;
        CursorLockMode oldLock; bool oldCursor;
        float speedMultiplier = 2f, flySpeed = 4f, maxStamina;
        int page;
        Material itemMaterial;
        List<Item> items = new List<Item>();
        readonly List<(Renderer renderer, Material[] original)> paintedItems = new List<(Renderer, Material[])>();
        readonly List<GameObject> traps = new List<GameObject>();
        readonly List<(EnemyAI enemy, Vector3 position, Quaternion rotation, bool wasEnabled)> frozen =
            new List<(EnemyAI, Vector3, Quaternion, bool)>();

        void Patch(Type type, string method, string prefix)
        {
            try
            {
                var target = AccessTools.Method(type, method);
                HarmonyInstance.Patch(target, new HarmonyMethod(typeof(Cheat).GetMethod(prefix, BindingFlags.NonPublic | BindingFlags.Static)));
            }
            catch (Exception e) { LoggerInstance.Error("Could not patch " + method + ": " + e); }
        }

        // Returning false skips the game's own method.
        static bool BlockCatch() => instance == null || !instance.god;
        static bool BlockFall() => instance == null || !(instance.god || instance.noFall || instance.noclip);

        // Enemies start their attack (and lock the camera) when closer than attackDistance.
        // A negative distance means they never get close enough.
        readonly List<(EnemyAI enemy, float distance)> pacified = new List<(EnemyAI, float)>();

        void Pacify()
        {
            foreach (var e in FindAll<EnemyAI>())
            {
                if (e.attackDistance < 0f) continue;
                pacified.Add((e, e.attackDistance));
                e.attackDistance = -1f;
            }
        }

        void ToggleGod()
        {
            god = !god;
            if (god) Pacify();
            else
            {
                foreach (var x in pacified) if (x.enemy != null) x.enemy.attackDistance = x.distance;
                pacified.Clear();
            }
        }

        void ResetExtras()
        {
            menuOpen = itemsTab = god = stamina = noFall = freeze = itemEsp = noTraps = false;
            pausedController = pausedInteraction = false;
            maxStamina = 0f; page = 0;
            items.Clear(); paintedItems.Clear(); traps.Clear(); frozen.Clear(); pacified.Clear();
            grannyTab = false; ResetGranny();
        }

        void ToggleMenu()
        {
            menuOpen = !menuOpen;
            selected = 0; activated = -1; buttons.Clear();
            var p = PlayerController.Instance;
            if (menuOpen)
            {
                oldLock = Cursor.lockState; oldCursor = Cursor.visible;
                if (p != null && p.enabled) { p.enabled = false; pausedController = true; }
                foreach (var i in FindAll<PlayerInteraction>()) if (i.enabled) { i.enabled = false; pausedInteraction = true; }
                items = FindAll<Item>();
            }
            else
            {
                if (p != null && pausedController) p.enabled = true;
                if (pausedInteraction) foreach (var i in FindAll<PlayerInteraction>()) i.enabled = true;
                pausedController = pausedInteraction = false;
                Cursor.lockState = oldLock; Cursor.visible = oldCursor;
            }
        }

        void UpdateExtras()
        {
            var p = PlayerController.Instance;
            if (p == null) return;
            if (stamina)
            {
                maxStamina = Math.Max(maxStamina, p.stamina);
                p.stamina = maxStamina;
            }
            if (noFall || god) { p.fallTimer = 0f; p.takingFallDamage = false; }
        }

        void LateExtras()
        {
            if (menuOpen) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            if (!freeze) return;
            foreach (var f in frozen)
                if (f.enemy != null) f.enemy.transform.SetPositionAndRotation(f.position, f.rotation);
        }

        void ToggleFreeze()
        {
            freeze = !freeze;
            if (freeze)
            {
                foreach (var e in FindAll<EnemyAI>())
                {
                    frozen.Add((e, e.transform.position, e.transform.rotation, e.enabled));
                    e.enabled = false;
                }
            }
            else
            {
                foreach (var f in frozen) if (f.enemy != null) f.enemy.enabled = f.wasEnabled;
                frozen.Clear();
            }
        }

        void HideTraps()
        {
            foreach (var t in FindAll<BeartrapTrigger>()) { traps.Add(t.gameObject); t.gameObject.SetActive(false); }
        }

        void ToggleTraps()
        {
            noTraps = !noTraps;
            if (noTraps) HideTraps();
            else
            {
                foreach (var t in traps) if (t != null) t.SetActive(true);
                traps.Clear();
            }
        }

        void ToggleItemEsp()
        {
            if (!itemEsp)
            {
                if (itemMaterial == null)
                {
                    var shader = Shader.Find("Hidden/Internal-Colored");
                    if (shader == null) { LoggerInstance.Msg("ESP shader not found in this game."); return; }
                    itemMaterial = new Material(shader);
                    itemMaterial.hideFlags = HideFlags.HideAndDontSave;
                    itemMaterial.SetColor("_Color", Color.green);
                    itemMaterial.SetInt("_ZTest", 8);
                    itemMaterial.SetInt("_ZWrite", 0);
                    itemMaterial.renderQueue = 5000;
                }
                itemEsp = true;
                PaintItems();
            }
            else
            {
                itemEsp = false;
                foreach (var x in paintedItems) if (x.renderer != null) x.renderer.sharedMaterials = x.original;
                paintedItems.Clear();
            }
        }

        void PaintItems()
        {
            foreach (var item in FindAll<Item>())
            {
                var renderers = item.GetComponentsInChildren<Renderer>();
                for (int i = 0; i < renderers.Length; i++)
                {
                    var r = renderers[i];
                    if (r == null) continue;
                    var current = r.sharedMaterials;
                    if (current.Length == 0 || current[0] == itemMaterial) continue;
                    var original = new Material[current.Length];
                    var green = new Material[current.Length];
                    for (int j = 0; j < current.Length; j++) { original[j] = current[j]; green[j] = itemMaterial; }
                    paintedItems.Add((r, original));
                    r.sharedMaterials = green;
                }
            }
        }

        void GoTo(Item item)
        {
            var p = PlayerController.Instance;
            if (p == null || item == null) return;
            p.controller.enabled = false;
            p.transform.position = item.transform.position + Vector3.up * 0.5f;
            p.verticalVelocity = default;
            p.fallTimer = 0f;
            p.controller.enabled = !noclip;
        }

        void Bring(Item item)
        {
            var p = PlayerController.Instance;
            if (p == null || item == null) return;
            var cam = p.playerCamera.transform;
            item.transform.position = cam.position + cam.forward * 1.2f;
        }

        void UnlockExit()
        {
            var exit = ExitDoor.Instance;
            if (exit == null) { LoggerInstance.Msg("No exit door here."); return; }
            exit.plankRemove1 = true; exit.plankRemove2 = true;
            exit.padlockLockRemoved = true; exit.powerCut1 = true; exit.powerCut2 = true;
            exit.padlockCodeRemoved = true; exit.batteryPlaced = true;
            LoggerInstance.Msg("Exit locks marked as done.");
        }

        // ---------- drawing ----------

        public override void OnGUI()
        {
            if (!menuOpen)
            {
                GUI.Label(new Rect(10, 10, 200, 22), "Aglet's cheats: press Insert");
                return;
            }
            buttons.Clear();
            try { if (grannyTab) DrawGranny(); else if (itemsTab) DrawItems(); else DrawMain(); }
            catch (Exception e) { LoggerInstance.Error("menu draw failed: " + e); menuOpen = true; }
        }

        // The game swallows clicks on normal GUI buttons, so mouse and keyboard are read here instead.
        readonly List<Rect> buttons = new List<Rect>();
        int selected, activated = -1;

        bool Button(float x, float y, float w, string text)
        {
            int index = buttons.Count;
            var rect = new Rect(x, y, w, 26);
            buttons.Add(rect);
            GUI.Box(rect, index == selected ? "> " + text + " <" : text);
            if (activated != index) return false;
            activated = -1;
            return true;
        }

        void MenuInput()
        {
            if (!menuOpen) return;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            int count = buttons.Count;
            if (count == 0) return;
            if (Input.GetKeyDown(KeyCode.DownArrow)) selected = (selected + 1) % count;
            if (Input.GetKeyDown(KeyCode.UpArrow)) selected = (selected + count - 1) % count;
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) activated = Math.Min(selected, count - 1);
            if (Input.GetMouseButtonDown(0))
            {
                var mouse = Input.mousePosition;
                float x = mouse.x, y = Screen.height - mouse.y;   // GUI counts from the top
                for (int i = 0; i < count; i++)
                {
                    var r = buttons[i];
                    if (x >= r.x && x <= r.x + r.width && y >= r.y && y <= r.y + r.height) { selected = activated = i; }
                }
            }
        }

        void Switch(ref float y, string name, bool on, Action action)
        {
            if (Button(20, y, 260, (on ? "[ON]   " : "[off]   ") + name)) Run(name, action);
            y += 29;
        }

        void Tabs()
        {
            if (Button(20, 36, 63, "Cheats")) itemsTab = grannyTab = false;
            if (Button(86, 36, 63, "Granny")) { grannyTab = true; itemsTab = false; }
            if (Button(152, 36, 63, "Items")) { itemsTab = true; grannyTab = false; items = FindAll<Item>(); }
            if (Button(218, 36, 62, "Close")) Run("menu", ToggleMenu);
        }

        void DrawMain()
        {
            GUI.Box(new Rect(10, 10, 280, 581), "Granny Cheat by Aglet");
            Tabs();
            float y = 68;
            Switch(ref y, "God mode", god, ToggleGod);
            Switch(ref y, "No enemies (F1)", noEnemies, ToggleEnemies);
            Switch(ref y, "Freeze enemies", freeze, ToggleFreeze);
            Switch(ref y, "Enemy ESP (F6)", esp, ToggleEsp);
            Switch(ref y, "Item ESP", itemEsp, ToggleItemEsp);
            Switch(ref y, "Noclip (F2)", noclip, ToggleNoclip);
            Switch(ref y, "Fullbright (F3)", bright, ToggleBright);
            Switch(ref y, "Fast (F4)", fast, ToggleFast);
            Switch(ref y, "Infinite stamina", stamina, () => stamina = !stamina);
            Switch(ref y, "No fall damage", noFall, () => noFall = !noFall);
            Switch(ref y, "No bear traps", noTraps, ToggleTraps);

            GUI.Label(new Rect(24, y + 3, 150, 24), "Run speed: x" + speedMultiplier);
            if (Button(180, y, 48, "-")) SetSpeed(speedMultiplier - 0.5f);
            if (Button(232, y, 48, "+")) SetSpeed(speedMultiplier + 0.5f);
            y += 29;
            GUI.Label(new Rect(24, y + 3, 150, 24), "Fly speed: " + flySpeed);
            if (Button(180, y, 48, "-")) flySpeed = Math.Max(1f, flySpeed - 1f);
            if (Button(232, y, 48, "+")) flySpeed = Math.Min(20f, flySpeed + 1f);
            y += 32;
            if (Button(20, y, 260, "Unlock doors (F5)")) Run("doors", UnlockDoors);
            y += 29;
            if (Button(20, y, 260, "Unlock exit door locks")) Run("exit", UnlockExit);
            y += 29;
            if (Button(20, y, 260, "ESCAPE now")) Run("escape", Escape);
        }

        void SetSpeed(float value)
        {
            bool was = fast;
            if (was) ToggleFast();
            speedMultiplier = Math.Clamp(value, 1f, 5f);
            if (was) ToggleFast();
        }

        void DrawItems()
        {
            const int perPage = 12;
            GUI.Box(new Rect(10, 10, 280, 440), "Items (" + items.Count + ") - by Aglet");
            Tabs();
            int pages = Math.Max(1, (items.Count + perPage - 1) / perPage);
            page = Math.Min(page, pages - 1);
            float y = 68;
            for (int i = page * perPage; i < items.Count && i < (page + 1) * perPage; i++)
            {
                var item = items[i];
                if (item == null) continue;
                GUI.Label(new Rect(24, y + 3, 140, 24), item.itemType.ToString());
                if (Button(170, y, 40, "Go")) Run("go", () => GoTo(item));
                if (Button(214, y, 66, "Bring")) Run("bring", () => Bring(item));
                y += 29;
            }
            if (Button(20, 418, 60, "<")) page = Math.Max(0, page - 1);
            GUI.Label(new Rect(115, 421, 100, 24), "Page " + (page + 1) + "/" + pages);
            if (Button(220, 418, 60, ">")) page = Math.Min(pages - 1, page + 1);
        }
    }
}
