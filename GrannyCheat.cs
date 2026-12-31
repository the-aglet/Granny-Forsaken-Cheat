using System;
using System.Collections.Generic;
using Il2Cpp;
using Il2CppInterop.Runtime;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(GrannyCheat.Cheat), "GrannyCheat", "3.0", "Aglet")]
[assembly: MelonGame("RavexStoner", "Granny Forsaken")]

namespace GrannyCheat
{
    public partial class Cheat : MelonMod
    {
        bool noEnemies, noclip, bright, fast, esp;
        Material espMaterial;
        readonly List<(Renderer renderer, Material[] original)> painted = new List<(Renderer, Material[])>();
        readonly List<GameObject> hidden = new List<GameObject>();
        GameObject lamp;
        Color oldAmbient; bool oldFog;
        float oldWalk, oldRun, oldCrouch, oldGravity, nextCheck;

        public override void OnInitializeMelon()
        {
            instance = this;
            Patch(typeof(PlayerController), "PlayerCaught", nameof(BlockCatch));
            Patch(typeof(PlayerController), "PlayerCaughtUnder", nameof(BlockCatch));
            Patch(typeof(PlayerController), "TakesFallDamage", nameof(BlockFall));
            Patch(typeof(SpiderKillTrigger), "OnTriggerStay", nameof(BlockCatch));
            LoggerInstance.Msg("Press Insert for the menu");
            LoggerInstance.Msg("F1 no enemies | F2 walk through walls | F3 bright | F4 fast | F5 unlock doors | F6 see enemies through walls");
        }

        public override void OnSceneWasLoaded(int buildIndex, string sceneName)
        {
            noEnemies = noclip = bright = fast = esp = false;
            painted.Clear();
            hidden.Clear();
            lamp = null;
            ResetExtras();
        }

        public override void OnUpdate()
        {
            if (Input.GetKeyDown(KeyCode.Insert)) Run("menu", ToggleMenu);
            Run("menu input", MenuInput);
            if (Input.GetKeyDown(KeyCode.F1)) Run("F1", ToggleEnemies);
            if (Input.GetKeyDown(KeyCode.F2)) Run("F2", ToggleNoclip);
            if (Input.GetKeyDown(KeyCode.F3)) Run("F3", ToggleBright);
            if (Input.GetKeyDown(KeyCode.F4)) Run("F4", ToggleFast);
            if (Input.GetKeyDown(KeyCode.F5)) Run("F5", UnlockDoors);
            if (Input.GetKeyDown(KeyCode.F6)) Run("F6", ToggleEsp);
            if (Input.GetKeyDown(KeyCode.F7)) Run("F7", ToggleGranny);
            if (Input.GetKeyDown(KeyCode.F8)) Run("F8", SpawnDummy);

            // The game can bring enemies back (for example on a new day).
            Run("extras", UpdateExtras);

            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + 1f;
                if (noEnemies) Run("enemies", HideEnemies);
                if (esp) Run("esp", PaintEnemies);
                if (itemEsp) Run("item esp", PaintItems);
                if (noTraps) Run("traps", HideTraps);
                if (god) Run("god", Pacify);
            }
        }

        public override void OnLateUpdate()
        {
            if (noclip) Run("fly", Fly);
            Run("late", LateExtras);
            Run("granny", DriveGranny);
        }

        void Run(string name, Action action)
        {
            try { action(); }
            catch (Exception e) { LoggerInstance.Error(name + " failed: " + e); }
        }

        static List<T> FindAll<T>() where T : Component
        {
            var list = new List<T>();
            var found = Resources.FindObjectsOfTypeAll(Il2CppType.Of<T>());
            for (int i = 0; i < found.Length; i++)
            {
                var item = found[i].TryCast<T>();
                if (item != null && item.gameObject.activeInHierarchy) list.Add(item);
            }
            return list;
        }

        void Hide(Component c)
        {
            hidden.Add(c.gameObject);
            c.gameObject.SetActive(false);
        }

        void HideEnemies()
        {
            foreach (var e in FindAll<EnemyAI>()) Hide(e);
            foreach (var s in FindAll<SpiderAi>()) Hide(s);
        }

        void ToggleEnemies()
        {
            noEnemies = !noEnemies;
            if (noEnemies) HideEnemies();
            else
            {
                foreach (var go in hidden) if (go != null) go.SetActive(true);
                hidden.Clear();
            }
            LoggerInstance.Msg("No enemies: " + noEnemies);
        }

        void ToggleEsp()
        {
            if (!esp)
            {
                if (espMaterial == null)
                {
                    var shader = Shader.Find("Hidden/Internal-Colored");
                    if (shader == null) { LoggerInstance.Msg("ESP shader not found in this game."); return; }
                    espMaterial = new Material(shader);
                    espMaterial.hideFlags = HideFlags.HideAndDontSave;
                    espMaterial.SetColor("_Color", Color.red);
                    espMaterial.SetInt("_ZTest", 8);  // draw even behind walls
                    espMaterial.SetInt("_ZWrite", 0);
                    espMaterial.renderQueue = 5000;
                }
                esp = true;
                PaintEnemies();
            }
            else
            {
                esp = false;
                foreach (var item in painted)
                    if (item.renderer != null) item.renderer.sharedMaterials = item.original;
                painted.Clear();
            }
            LoggerInstance.Msg("See enemies through walls: " + esp);
        }

        void PaintEnemies()
        {
            foreach (var e in FindAll<EnemyAI>()) Paint(e);
            foreach (var s in FindAll<SpiderAi>()) Paint(s);
        }

        void Paint(Component enemy)
        {
            var renderers = enemy.GetComponentsInChildren<Renderer>();
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                var current = r.sharedMaterials;
                if (current.Length == 0 || current[0] == espMaterial) continue;
                var original = new Material[current.Length];
                var red = new Material[current.Length];
                for (int j = 0; j < current.Length; j++) { original[j] = current[j]; red[j] = espMaterial; }
                painted.Add((r, original));
                r.sharedMaterials = red;
            }
        }

        void ToggleNoclip()
        {
            var p = PlayerController.Instance;
            if (p == null) { LoggerInstance.Msg("Start a game first."); return; }
            noclip = !noclip;
            if (noclip) oldGravity = p.gravity;
            p.gravity = noclip ? 0f : oldGravity;
            p.verticalVelocity = default;
            p.fallTimer = 0f;
            p.takingFallDamage = false;
            p.controller.enabled = !noclip;
            LoggerInstance.Msg("Walk through walls: " + noclip);
        }

        void Fly()
        {
            var p = PlayerController.Instance;
            if (p == null) { noclip = false; return; }
            var cam = p.playerCamera.transform;
            var move = Vector3.zero;
            if (Input.GetKey(KeyCode.W)) move += cam.forward;
            if (Input.GetKey(KeyCode.S)) move -= cam.forward;
            if (Input.GetKey(KeyCode.D)) move += cam.right;
            if (Input.GetKey(KeyCode.A)) move -= cam.right;
            if (Input.GetKey(KeyCode.Space)) move += Vector3.up;
            if (Input.GetKey(KeyCode.LeftControl)) move -= Vector3.up;
            float speed = Input.GetKey(KeyCode.LeftShift) ? flySpeed * 2f : flySpeed;
            p.fallTimer = 0f;
            p.transform.position += move * speed * Time.deltaTime;
        }

        void ToggleBright()
        {
            bright = !bright;
            if (bright)
            {
                oldAmbient = RenderSettings.ambientLight;
                oldFog = RenderSettings.fog;
                RenderSettings.ambientLight = Color.white;
                RenderSettings.fog = false;
                var p = PlayerController.Instance;
                if (p != null)
                {
                    lamp = new GameObject("CheatLamp");
                    lamp.transform.SetParent(p.playerCamera.transform, false);
                    var light = lamp.AddComponent<Light>();
                    light.type = LightType.Point;
                    light.range = 40f;
                    light.intensity = 2f;
                }
            }
            else
            {
                RenderSettings.ambientLight = oldAmbient;
                RenderSettings.fog = oldFog;
                if (lamp != null) UnityEngine.Object.Destroy(lamp);
            }
            LoggerInstance.Msg("Bright: " + bright);
        }

        void ToggleFast()
        {
            var p = PlayerController.Instance;
            if (p == null) { LoggerInstance.Msg("Start a game first."); return; }
            fast = !fast;
            if (fast)
            {
                oldWalk = p.walkSpeed; oldRun = p.runSpeed; oldCrouch = p.crouchSpeed;
                p.walkSpeed *= speedMultiplier; p.runSpeed *= speedMultiplier; p.crouchSpeed *= speedMultiplier;
            }
            else
            {
                p.walkSpeed = oldWalk; p.runSpeed = oldRun; p.crouchSpeed = oldCrouch;
            }
            LoggerInstance.Msg("Fast: " + fast);
        }

        void UnlockDoors()
        {
            var doors = FindAll<Door>();
            foreach (var d in doors) { d.isLocked = false; d.canInteract = true; }
            LoggerInstance.Msg("Unlocked doors: " + doors.Count);
        }
    }
}
