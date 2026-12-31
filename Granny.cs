using System.Collections.Generic;
using Il2Cpp;
using Il2CppInterop.Runtime;
using UnityEngine;

namespace GrannyCheat
{
    public partial class Cheat
    {
        GrannyAI body;
        Transform cam, camParent;
        Vector3 camPos; Quaternion camRot;
        float yaw, pitch, attackUntil;
        string currentAnim;
        bool hadGod;
        readonly List<GameObject> dummies = new List<GameObject>();

        void ResetGranny() { body = null; dummies.Clear(); currentAnim = null; }

        void ToggleGranny()
        {
            var p = PlayerController.Instance;
            if (p == null) { LoggerInstance.Msg("Start a game first."); return; }
            if (body != null) { StopGranny(); return; }

            if (noEnemies) ToggleEnemies();
            if (freeze) ToggleFreeze();
            if (esp) ToggleEsp();
            if (noclip) ToggleNoclip();
            var found = FindAll<GrannyAI>();
            if (found.Count == 0) { LoggerInstance.Msg("Granny is not on the map."); return; }

            hadGod = god;
            if (!god) ToggleGod();
            body = found[0];
            body.enabled = false;
            body.agent.ResetPath();
            body.agent.updateRotation = false;

            p.enabled = false;
            p.controller.enabled = false;
            foreach (var i in FindAll<PlayerInteraction>()) i.enabled = false;
            pausedController = pausedInteraction = false;

            var t = p.playerCamera.transform;
            cam = t; camParent = t.parent; camPos = t.localPosition; camRot = t.localRotation;
            cam.SetParent(null, true);
            yaw = body.transform.eulerAngles.y; pitch = 0f; currentAnim = null;
            LoggerInstance.Msg("Playing as Granny.");
        }

        void StopGranny()
        {
            var p = PlayerController.Instance;
            if (body != null)
            {
                body.agent.updateRotation = true;
                body.enabled = true;
            }
            body = null;
            if (cam != null)
            {
                cam.SetParent(camParent, false);
                cam.localPosition = camPos; cam.localRotation = camRot;
            }
            if (p != null)
            {
                p.controller.enabled = true;
                // While the menu is open the player stays paused until it closes.
                if (menuOpen) pausedController = pausedInteraction = true;
                else
                {
                    p.enabled = true;
                    foreach (var i in FindAll<PlayerInteraction>()) i.enabled = true;
                }
            }
            if (god && !hadGod) ToggleGod();
        }

        void Animate(AnimationClip clip)
        {
            if (clip == null || body.anim == null || clip.name == currentAnim) return;
            currentAnim = clip.name;
            body.anim.CrossFade(clip.name, 0.15f);
        }

        void DriveGranny()
        {
            if (body == null) return;
            float x = 0f, z = 0f;
            if (!menuOpen)
            {
                yaw += Input.GetAxis("Mouse X") * 2f;
                pitch = System.Math.Clamp(pitch - Input.GetAxis("Mouse Y") * 2f, -70f, 70f);
                if (Input.GetKey(KeyCode.W)) z += 1f;
                if (Input.GetKey(KeyCode.S)) z -= 1f;
                if (Input.GetKey(KeyCode.D)) x += 1f;
                if (Input.GetKey(KeyCode.A)) x -= 1f;
                if (Input.GetMouseButtonDown(0) && Time.time >= attackUntil) Attack();
            }
            var t = body.transform;
            t.rotation = Quaternion.Euler(0f, yaw, 0f);
            var move = t.forward * z + t.right * x;
            bool moving = x != 0f || z != 0f;
            if (moving)
            {
                float speed = Input.GetKey(KeyCode.LeftShift) ? 4.5f : 2.2f;
                body.agent.Move(move.normalized * speed * Time.deltaTime);
            }
            if (Time.time >= attackUntil) Animate(moving ? body.walkAnim : body.idleAnim);
            cam.position = t.position + Vector3.up * 1.6f + t.forward * 0.35f;
            cam.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        bool InReach(Vector3 target)
        {
            var offset = target - body.transform.position;
            return offset.magnitude < 2.5f && Vector3.Dot(offset.normalized, body.transform.forward) > 0.3f;
        }

        void Attack()
        {
            attackUntil = Time.time + 1.2f;
            currentAnim = null;
            Animate(body.attackAnim);
            foreach (var dummy in dummies)
            {
                if (dummy == null || !InReach(dummy.transform.position)) continue;
                var parts = dummy.GetComponentsInChildren<Rigidbody>();
                for (int i = 0; i < parts.Length; i++)
                {
                    parts[i].isKinematic = false;
                    parts[i].AddForce(body.transform.forward * 4f + Vector3.up * 2f, ForceMode.VelocityChange);
                }
            }
            foreach (var spider in FindAll<SpiderAi>())
                if (InReach(spider.transform.position)) Hide(spider);
        }

        void SpawnDummy()
        {
            var p = PlayerController.Instance;
            if (p == null || p.playerRagdoll == null) { LoggerInstance.Msg("No ragdoll to copy."); return; }
            var from = body != null ? body.transform : p.transform;
            var dummy = UnityEngine.Object.Instantiate(p.playerRagdoll.gameObject);
            dummy.transform.position = from.position + from.forward * 2f;
            dummy.transform.rotation = Quaternion.Euler(0f, from.eulerAngles.y + 180f, 0f);
            // The death ragdoll may carry its own camera, which would take over the screen.
            var cameras = dummy.GetComponentsInChildren<Camera>(true);
            for (int i = 0; i < cameras.Length; i++) cameras[i].gameObject.SetActive(false);
            var parts = dummy.GetComponentsInChildren<Rigidbody>(true);
            for (int i = 0; i < parts.Length; i++) parts[i].isKinematic = true;   // stands until hit
            dummy.SetActive(true);
            dummies.Add(dummy);
        }

        void RemoveDummies()
        {
            foreach (var d in dummies) if (d != null) UnityEngine.Object.Destroy(d);
            dummies.Clear();
        }

        void Escape()
        {
            if (body != null) StopGranny();
            if (menuOpen) ToggleMenu();
            UnlockExit();
            var exit = ExitDoor.Instance;
            if (exit != null) exit.doorUnlocked = true;

            var found = Resources.FindObjectsOfTypeAll(Il2CppType.Of<ExitDoorCollider>());
            for (int i = 0; i < found.Length; i++)
            {
                var door = found[i].TryCast<ExitDoorCollider>();
                if (door == null) continue;
                door.gameObject.SetActive(true);
                door.canInteract = true;
                door.OnInteract();
                LoggerInstance.Msg("Escaping.");
                return;
            }
            LoggerInstance.Msg("No exit found. Start a game first.");
        }

        void DrawGranny()
        {
            GUI.Box(new Rect(10, 10, 280, 250), "Play as Granny - by Aglet");
            Tabs();
            float y = 68;
            Switch(ref y, "Play as Granny (F7)", body != null, ToggleGranny);
            if (Button(20, y, 260, "Spawn dummy (F8)")) Run("dummy", SpawnDummy);
            y += 29;
            if (Button(20, y, 260, "Remove dummies")) Run("remove", RemoveDummies);
            y += 32;
            GUI.Label(new Rect(24, y, 260, 90), "WASD move, Shift run\nMouse look, left click attack\nF7 switches back");
        }
    }
}
