using System.Collections.Generic;
using UnityEngine;

namespace CryptoHeist
{
    /// <summary>
    /// Loads the imported art (Quaternius CC0 models in Resources/Quaternius).
    /// Static models are OBJ files authored +Y up, +Z front, origin at the bottom
    /// centre; characters are the original animated FBX files. Everything is
    /// measured at runtime and scaled to the size asked for, so the result does
    /// not depend on Unity's import scale. If a model is missing, callers fall
    /// back to the code-generated version.
    /// </summary>
    public static class Kit
    {
        const string Folder = "Quaternius/", CustomFolder = "Custom/";
        static readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
        static readonly Dictionary<string, string> paths = new Dictionary<string, string>();
        static readonly Dictionary<string, Bounds> measured = new Dictionary<string, Bounds>();

        /// <summary>
        /// Your own art wins: put a model or prefab in Assets/Resources/Custom under one of these
        /// slot names and it replaces the bundled model everywhere. See docs/REALISTIC.md.
        /// </summary>
        static readonly Dictionary<string, string> Slots = new Dictionary<string, string>
        {
            { "Car_Cop", "Car_Police" }, { "Car_NormalCar1", "Car_1" }, { "Car_SportsCar", "Car_2" }, { "Car_NormalCar2", "Car_3" },
            { "Car_SUV", "Car_4" }, { "Car_Taxi", "Car_5" }, { "Car_SportsCar2", "Car_6" },
            { "Building4", "Building_1" }, { "Building3_Big", "Building_2" }, { "Building1_Small", "Building_3" },
            { "Building2_Small", "Building_4" }, { "Building3_Small", "Building_5" },
            { "Streetlight_Single", "Streetlight" },
        };

        public static GameObject Prefab(string name)
        {
            GameObject p;
            if (prefabs.TryGetValue(name, out p)) return p;
            string slot;
            if (!Slots.TryGetValue(name, out slot)) slot = name;
            string path = CustomFolder + slot;
            p = Resources.Load<GameObject>(path);
            if (p == null) { path = "Models/" + name; p = Resources.Load<GameObject>(path); }      // made in Blender for this game
            if (p == null) { path = Folder + name; p = Resources.Load<GameObject>(path); }
            prefabs[name] = p;
            paths[name] = p != null ? path : null;
            return p;
        }

        /// <summary>Resources path the model was loaded from (null if missing).</summary>
        public static string PathOf(string name)
        {
            Prefab(name);
            string path;
            paths.TryGetValue(name, out path);
            return path;
        }

        public static bool IsCustom(string name)
        {
            string path = PathOf(name);
            return path != null && path.StartsWith(CustomFolder);
        }

        public static bool Has(string name) { return Prefab(name) != null; }

        /// <summary>Bounds of the model as imported (unscaled, unrotated).</summary>
        public static Bounds Measure(string name)
        {
            Bounds b;
            if (measured.TryGetValue(name, out b)) return b;
            var temp = Object.Instantiate(Prefab(name));
            bool any = false;
            foreach (var r in temp.GetComponentsInChildren<Renderer>())
            {
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            if (!any) b = new Bounds(Vector3.zero, Vector3.one);
            temp.SetActive(false);
            Object.Destroy(temp);
            measured[name] = b;
            return b;
        }

        /// <summary>Scale that makes the model's extent along an axis (0 = X, 1 = Y, 2 = Z) equal to size.</summary>
        public static float ScaleToFit(string name, int axis, float size)
        {
            float have = Measure(name).size[axis];
            return have > 1e-5f ? size / have : 1f;
        }

        /// <summary>
        /// Instantiate a model under parent. The returned holder sits at localPos with its
        /// origin at the model's bottom centre (or its full centre when centerY is set).
        /// </summary>
        public static Transform Spawn(string name, Transform parent, Vector3 localPos, float yaw, float scale, bool centerY = false, bool keepOrigin = false)
        {
            Bounds b = Measure(name);
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            holder.localPosition = localPos;
            holder.localRotation = Quaternion.Euler(0, yaw, 0);
            holder.localScale = Vector3.one * scale;
            var inst = Object.Instantiate(Prefab(name));
            inst.transform.SetParent(holder, false);
            // keepOrigin: trust the model's own pivot (used for parts that rotate, like a turret head).
            if (!keepOrigin) inst.transform.localPosition = inst.transform.localPosition - new Vector3(b.center.x, centerY ? b.center.y : b.min.y, b.center.z);
            foreach (var c in inst.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            if (!IsCustom(name)) Mats.Apply(name, inst);
            return holder;
        }
    }
}
