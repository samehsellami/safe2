using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SafeGestures.Editor
{
    /// <summary>
    /// Assemble l'environnement hospitalier modulaire (couloir + salle de simulation séparés par une cloison avec porte)
    /// à partir des FBX du pack MadDuck classés par nom (sol, mur, porte, fenêtre, plafond, lit, chariot, mobilier).
    /// Le placement utilise les boîtes englobantes : il ne dépend ni du pivot ni de l'orientation d'origine des modules.
    /// </summary>
    public static class HospitalLayoutBuilder
    {
        public enum Category { Floor, Wall, Door, Window, Ceiling, Bed, Cart, Prop }

        private static readonly (Category category, string[] keywords)[] Keywords =
        {
            (Category.Door, new[] { "door", "porte" }),
            (Category.Window, new[] { "window", "fenetre", "glass" }),
            (Category.Floor, new[] { "floor", "sol", "ground", "tile" }),
            (Category.Ceiling, new[] { "ceiling", "plafond", "roof" }),
            (Category.Wall, new[] { "wall", "mur" }),
            (Category.Bed, new[] { "bed", "lit_" }),
            (Category.Cart, new[] { "cart", "trolley", "chariot" })
        };

        public sealed class Layout
        {
            public Rect Room;
            public Rect Corridor;
            public float WallHeight;
            public Vector3 VictimPosition;
            public Vector3 PlayerSpawnCorridor;
            public Vector3 PlayerSpawnRoom;
            public Vector3 WitnessPosition;
            public Vector3 DoorPosition;
            public Vector3 TrainerPosition;
        }

        public static Category Classify(string path)
        {
            string n = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            foreach (var (category, keywords) in Keywords)
                if (keywords.Any(k => n.Contains(k))) return category;
            return Category.Prop;
        }

        /// <summary>Boîte englobante d'un prefab (instancié temporairement).</summary>
        public static Bounds MeasurePrefab(GameObject prefab)
        {
            if (prefab == null) return new Bounds();
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.hideFlags = HideFlags.HideAndDontSave;
            var bounds = Measure(instance);
            Object.DestroyImmediate(instance);
            return bounds;
        }

        public static Bounds Measure(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            return b;
        }

        /// <param name="withCorridor">Vrai pour S03 (couloir + salle) ; faux pour S02 et S04 (salle seule).</param>
        /// <param name="size">Largeur de la salle (x), profondeur de la salle (y), profondeur du couloir (z), en mètres.</param>
        public static Layout Build(Transform parent, bool withCorridor, Vector3 size, SetupReport report)
        {
            var byCategory = HospitalImportPipeline.ModelPaths()
                .GroupBy(Classify)
                .ToDictionary(g => g.Key, g => g.Select(p => AssetDatabase.LoadAssetAtPath<GameObject>(p)).Where(p => p != null).ToList());

            GameObject First(Category c) => byCategory.TryGetValue(c, out var l) && l.Count > 0 ? l[0] : null;
            var floor = First(Category.Floor);
            var wall = First(Category.Wall);
            if (floor == null || wall == null)
            {
                report.Error("Modules sol/mur introuvables dans HospitalAssets/FBX (noms contenant « floor » et « wall » attendus).");
                return null;
            }

            var floorSize = MeasurePrefab(floor).size;
            var wallSize = MeasurePrefab(wall).size;
            float tileX = Mathf.Max(0.5f, floorSize.x), tileZ = Mathf.Max(0.5f, floorSize.z);
            int nx = Mathf.Max(2, Mathf.CeilToInt(size.x / tileX));
            int nzRoom = Mathf.Max(2, Mathf.CeilToInt(size.y / tileZ));
            int nzCorridor = withCorridor ? Mathf.Max(1, Mathf.CeilToInt(size.z / tileZ)) : 0;
            float width = nx * tileX;
            var layout = new Layout
            {
                Room = new Rect(-width / 2f, 0f, width, nzRoom * tileZ),
                Corridor = new Rect(-width / 2f, -nzCorridor * tileZ, width, nzCorridor * tileZ),
                WallHeight = Mathf.Max(2.4f, wallSize.y)
            };

            var root = new GameObject(withCorridor ? "Hopital_Couloir_Salle" : "Hopital_Salle").transform;
            root.SetParent(parent, false);

            Tile(floor, layout.Room, 0f, root, "Sol_Salle", Anchor.TopCorner);
            if (withCorridor) Tile(floor, layout.Corridor, 0f, root, "Sol_Couloir", Anchor.TopCorner);
            var ceiling = First(Category.Ceiling);
            if (ceiling != null)
            {
                Tile(ceiling, layout.Room, layout.WallHeight, root, "Plafond_Salle", Anchor.MinCorner);
                if (withCorridor) Tile(ceiling, layout.Corridor, layout.WallHeight, root, "Plafond_Couloir", Anchor.MinCorner);
            }

            float zMin = withCorridor ? layout.Corridor.yMin : layout.Room.yMin;
            float zMax = layout.Room.yMax;
            float xMin = layout.Room.xMin, xMax = layout.Room.xMax;
            var door = First(Category.Door);
            var window = First(Category.Window);

            // Murs extérieurs ; fenêtre au fond de la salle.
            WallLine(wall, new Vector3(xMin, 0, zMax), new Vector3(xMax, 0, zMax), Vector3.forward, root, "Mur_Fond", window, 0.5f);
            WallLine(wall, new Vector3(xMin, 0, zMin), new Vector3(xMin, 0, zMax), Vector3.left, root, "Mur_Gauche", null, -1f);
            WallLine(wall, new Vector3(xMax, 0, zMin), new Vector3(xMax, 0, zMax), Vector3.right, root, "Mur_Droit", null, -1f);
            WallLine(wall, new Vector3(xMin, 0, zMin), new Vector3(xMax, 0, zMin), Vector3.back, root, withCorridor ? "Mur_Couloir" : "Mur_Entree",
                withCorridor ? null : door, withCorridor ? -1f : 0.5f);
            // Cloison salle / couloir avec porte au centre.
            if (withCorridor) WallLine(wall, new Vector3(xMin, 0, 0), new Vector3(xMax, 0, 0), Vector3.back, root, "Cloison_Porte", door, 0.5f);

            // Mobilier : lits le long du mur droit, chariot, autres modules répartis le long des murs (centre de la salle libre).
            if (byCategory.TryGetValue(Category.Bed, out var beds))
                for (int i = 0; i < beds.Count && i < 3; i++)
                    PlaceProp(beds[i], new Vector3(xMax - 1.2f, 0f, zMax - 1.6f - i * 2.6f), 0f, root, "Lit_" + (i + 1));
            PlaceProp(First(Category.Cart), new Vector3(xMax - 2.6f, 0f, zMax - 0.7f), 0f, root, "Chariot");
            if (byCategory.TryGetValue(Category.Prop, out var props))
            {
                var slots = new System.Collections.Generic.List<(Vector3 position, float yaw)>();
                for (float z = layout.Room.yMin + 1.2f; z < zMax - 1.5f; z += 1.6f) slots.Add((new Vector3(xMin + 0.6f, 0f, z), 90f));
                for (float x = xMin + 1f; x < xMax - 3.5f; x += 1.8f) slots.Add((new Vector3(x, 0f, zMax - 0.6f), 180f));
                if (withCorridor)
                    for (float x = xMin + 0.8f; x < xMax - 0.8f; x += 1.8f) slots.Add((new Vector3(x, 0f, layout.Corridor.yMin + 0.6f), 0f));
                // Le pack gratuit compte peu de meubles : on les réutilise pour garnir tous les emplacements le long des murs.
                for (int i = 0; i < slots.Count && props.Count > 0; i++)
                {
                    var prop = props[i % props.Count];
                    PlaceProp(prop, slots[i].position, slots[i].yaw, root, prop.name + "_" + (i + 1));
                }
            }

            HospitalDecorBuilder.Build(root, layout, withCorridor, ceiling != null, beds != null && beds.Count > 0);

            foreach (var t in root.GetComponentsInChildren<Transform>())
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);

            float roomCenterZ = layout.Room.center.y;
            layout.VictimPosition = new Vector3(0f, 0f, roomCenterZ - 0.4f);
            layout.WitnessPosition = new Vector3(xMax - 2.4f, 0f, layout.Room.yMin + 1.8f);
            layout.DoorPosition = new Vector3(0f, 0f, withCorridor ? 0.4f : layout.Room.yMin + 0.6f);
            layout.TrainerPosition = new Vector3(xMin + 1.0f, 0f, roomCenterZ + 1.2f);
            layout.PlayerSpawnCorridor = withCorridor ? new Vector3(0f, 0.05f, layout.Corridor.center.y) : new Vector3(0f, 0.05f, layout.Room.yMin + 1f);
            layout.PlayerSpawnRoom = new Vector3(0f, 0.05f, layout.Room.yMin + 1.2f);
            report.Info($"Hôpital : salle {width:0.0} × {layout.Room.height:0.0} m" + (withCorridor ? $", couloir {width:0.0} × {layout.Corridor.height:0.0} m" : string.Empty) +
                        $", hauteur {layout.WallHeight:0.0} m, porte {(door ? door.name : "absente (ouverture libre)")}, fenêtre {(window ? window.name : "absente")}.");
            return layout;
        }

        /// <param name="anchor">TopCorner : le dessus du module est à la hauteur y (sols) ; MinCorner : le dessous (plafonds).</param>
        private static void Tile(GameObject module, Rect area, float y, Transform parent, string name, Anchor anchor)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            var size = MeasurePrefab(module).size;
            float sx = Mathf.Max(0.5f, size.x), sz = Mathf.Max(0.5f, size.z);
            for (float x = area.xMin; x < area.xMax - 0.01f; x += sx)
            for (float z = area.yMin; z < area.yMax - 0.01f; z += sz)
                Place(module, group, Quaternion.identity, new Vector3(x, y, z), anchor);
        }

        /// <summary>Aligne des segments de mur le long d'une arête ; <paramref name="special"/> remplace le segment à la position relative donnée.</summary>
        private static void WallLine(GameObject wall, Vector3 from, Vector3 to, Vector3 outward, Transform parent, string name, GameObject special, float specialAt)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            Vector3 dir = (to - from);
            float length = dir.magnitude;
            dir.Normalize();

            var size = MeasurePrefab(wall).size;
            bool longOnX = size.x >= size.z;
            float segment = Mathf.Max(0.5f, longOnX ? size.x : size.z);
            float thickness = Mathf.Max(0.05f, longOnX ? size.z : size.x);
            bool edgeAlongX = Mathf.Abs(dir.x) > 0.5f;
            var rotation = Quaternion.Euler(0f, longOnX == edgeAlongX ? 0f : 90f, 0f);

            int count = Mathf.Max(1, Mathf.CeilToInt(length / segment - 0.05f));
            int specialIndex = special != null && specialAt >= 0f ? Mathf.Clamp(Mathf.FloorToInt(count * specialAt), 0, count - 1) : -1;
            for (int i = 0; i < count; i++)
            {
                Vector3 center = from + dir * (segment * (i + 0.5f)) + outward * (thickness * 0.5f);
                if (i != specialIndex)
                {
                    Place(wall, group, rotation, center, Anchor.BottomCenter);
                    continue;
                }

                var specialSize = MeasurePrefab(special).size;
                float specialLength = Mathf.Max(specialSize.x, specialSize.z);
                bool fullModule = specialLength > segment * 0.8f && specialSize.y > size.y * 0.8f;
                bool isDoor = Classify(AssetDatabase.GetAssetPath(special)) == Category.Door;
                var specialRotation = Quaternion.Euler(0f, (specialSize.x >= specialSize.z) == edgeAlongX ? 0f : 90f, 0f);
                if (fullModule)
                {
                    // Module mur-avec-porte ou mur-avec-fenêtre : il remplace le segment.
                    Place(special, group, specialRotation, center, Anchor.BottomCenter);
                }
                else if (isDoor)
                {
                    // Battant seul : l'ouverture reste libre et le battant est posé ouvert, perpendiculaire au mur.
                    var leaf = Place(special, group, specialRotation * Quaternion.Euler(0f, 90f, 0f),
                        center + dir * (segment * 0.5f - specialLength * 0.5f) - outward * (specialLength * 0.5f + thickness), Anchor.BottomCenter);
                    leaf.name = special.name + "_Ouverte";
                }
                else
                {
                    // Fenêtre seule : le mur est conservé, la vitre est posée devant à hauteur d'appui.
                    Place(wall, group, rotation, center, Anchor.BottomCenter);
                    Place(special, group, specialRotation, center - outward * (thickness * 0.5f + 0.02f) + Vector3.up * 0.9f, Anchor.BottomCenter);
                }
            }
        }

        private static void PlaceProp(GameObject prefab, Vector3 position, float yaw, Transform parent, string name)
        {
            if (prefab == null) return;
            var go = Place(prefab, parent, Quaternion.Euler(0f, yaw, 0f), position, Anchor.BottomCenter);
            if (go != null) go.name = name;
        }

        private enum Anchor { MinCorner, TopCorner, BottomCenter }

        private static GameObject Place(GameObject prefab, Transform parent, Quaternion rotation, Vector3 target, Anchor anchor)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.rotation = rotation;
            go.transform.position = Vector3.zero;
            var b = Measure(go);
            Vector3 reference;
            switch (anchor)
            {
                case Anchor.MinCorner: reference = b.min; break;
                case Anchor.TopCorner: reference = new Vector3(b.min.x, b.max.y, b.min.z); break;
                default: reference = new Vector3(b.center.x, b.min.y, b.center.z); break;
            }
            go.transform.position = target - reference;
            return go;
        }
    }
}
