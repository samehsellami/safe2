using UnityEditor;
using UnityEngine;

namespace SafeGestures.Editor
{
    /// <summary>
    /// Habillage procédural ajouté au pack hôpital (le pack gratuit n'a ni plafond ni signalétique) :
    /// plafond, dalles lumineuses, plinthes et soubassement, rideaux entre les lits, sièges et main courante dans le couloir,
    /// panneaux « Salle de soins », affiche « Gestes qui sauvent », boîtier DAE, distributeur de gel, horloge.
    /// Tout est généré en primitives URP : aucun asset tiers supplémentaire.
    /// </summary>
    public static class HospitalDecorBuilder
    {
        private static string Mat(string name) => SgPaths.Panels + "/Decor/M_" + name + ".mat";

        private static Material ceilingMat, lightMat, baseboardMat, wainscotMat, curtainMat, metalMat, seatMat, signMat, greenMat, whiteMat, darkMat, posterMat;

        public static void Build(Transform parent, HospitalLayoutBuilder.Layout layout, bool withCorridor, bool hasCeilingModule, bool hasBeds)
        {
            SgPaths.EnsureFolder(SgPaths.Panels + "/Decor");
            ceilingMat = UrpMaterialFactory.Solid(Mat("Plafond"), new Color(0.93f, 0.94f, 0.95f), 0.1f);
            lightMat = Emissive(Mat("DalleLumineuse"), new Color(1f, 0.99f, 0.95f), 2.2f);
            baseboardMat = UrpMaterialFactory.Solid(Mat("Plinthe"), new Color(0.18f, 0.36f, 0.40f), 0.4f);
            wainscotMat = UrpMaterialFactory.Solid(Mat("Soubassement"), new Color(0.66f, 0.82f, 0.80f), 0.35f);
            curtainMat = UrpMaterialFactory.Solid(Mat("Rideau"), new Color(0.55f, 0.72f, 0.86f), 0.05f);
            metalMat = UrpMaterialFactory.Solid(Mat("Metal"), new Color(0.75f, 0.77f, 0.8f), 0.8f);
            seatMat = UrpMaterialFactory.Solid(Mat("Siege"), new Color(0.15f, 0.42f, 0.62f), 0.3f);
            signMat = UrpMaterialFactory.Solid(Mat("Panneau"), new Color(0.07f, 0.32f, 0.55f), 0.4f);
            greenMat = UrpMaterialFactory.Solid(Mat("VertSecours"), new Color(0.05f, 0.55f, 0.3f), 0.5f);
            whiteMat = UrpMaterialFactory.Solid(Mat("Blanc"), Color.white, 0.5f);
            darkMat = UrpMaterialFactory.Solid(Mat("Sombre"), new Color(0.1f, 0.1f, 0.12f), 0.4f);
            posterMat = UrpMaterialFactory.Solid(Mat("Affiche"), new Color(0.98f, 0.95f, 0.86f), 0.1f);

            var root = new GameObject("Habillage").transform;
            root.SetParent(parent, false);
            var room = layout.Room;
            var corridor = layout.Corridor;
            float h = layout.WallHeight;
            float zMin = withCorridor ? corridor.yMin : room.yMin;
            float entranceFace = withCorridor ? 0f : room.yMin;

            // Plafond (si le pack n'en fournit pas) et dalles lumineuses au droit des plafonniers (grille de 3 m).
            if (!hasCeilingModule)
                Box(root, "Plafond", new Vector3(room.center.x, h + 0.05f, (zMin + room.yMax) / 2f), new Vector3(room.width + 0.4f, 0.1f, room.yMax - zMin + 0.4f), ceilingMat);
            for (float x = room.xMin + 1.5f; x < room.xMax; x += 3f)
            for (float z = room.yMin + 1.5f; z < room.yMax; z += 3f)
                Box(root, "Dalle_Lumineuse", new Vector3(x, h - 0.01f, z), new Vector3(1.2f, 0.02f, 0.6f), lightMat, false);
            if (withCorridor)
                for (float x = corridor.xMin + 1.5f; x < corridor.xMax; x += 3f)
                    Box(root, "Dalle_Lumineuse_Couloir", new Vector3(x, h - 0.01f, corridor.center.y), new Vector3(1.2f, 0.02f, 0.6f), lightMat, false);

            // Plinthes et soubassement sur les murs latéraux et le fond (faces intérieures).
            WallTrim(root, new Vector3(room.xMin, 0, zMin), new Vector3(room.xMin, 0, room.yMax), Vector3.right);
            WallTrim(root, new Vector3(room.xMax, 0, zMin), new Vector3(room.xMax, 0, room.yMax), Vector3.left);
            WallTrim(root, new Vector3(room.xMin, 0, room.yMax), new Vector3(room.xMax, 0, room.yMax), Vector3.back);
            if (withCorridor) WallTrim(root, new Vector3(corridor.xMin, 0, corridor.yMin), new Vector3(corridor.xMax, 0, corridor.yMin), Vector3.forward);

            // Rideaux de séparation entre les lits (mur droit).
            if (hasBeds)
                for (int i = 0; i < 2; i++)
                {
                    float z = room.yMax - 1.6f - 1.3f - i * 2.6f;
                    if (z < room.yMin + 3f) break;
                    Box(root, "Rideau_" + (i + 1), new Vector3(room.xMax - 1.25f, 1.15f, z), new Vector3(2.2f, 1.9f, 0.02f), curtainMat);
                    Box(root, "Rail_Rideau_" + (i + 1), new Vector3(room.xMax - 1.25f, 2.15f, z), new Vector3(2.3f, 0.03f, 0.03f), metalMat, false);
                }

            // Couloir : sièges d'attente contre la cloison, main courante, panneau suspendu au-dessus de la porte.
            if (withCorridor)
            {
                for (float x = corridor.xMin + 1.2f; x < corridor.xMax - 1f; x += 0.7f)
                {
                    if (Mathf.Abs(x) < 1.6f) continue; // passage de la porte
                    Chair(root, new Vector3(x, 0f, -0.55f), 0f); // dossier côté cloison, face au couloir
                }
                Box(root, "Main_Courante", new Vector3(corridor.center.x, 0.9f, corridor.yMin + 0.07f), new Vector3(corridor.width - 0.4f, 0.05f, 0.05f), metalMat, false);
                Sign(root, "Panneau_Salle", new Vector3(0f, h - 0.45f, -0.7f), 0f, new Vector3(1.6f, 0.4f, 0.04f), "SALLE DE SOINS 3", signMat);
                Sign(root, "Panneau_Sortie", new Vector3(corridor.xMin + 1.2f, h - 0.4f, corridor.center.y), -90f, new Vector3(1.0f, 0.3f, 0.04f), "SORTIE >", greenMat);
            }

            // Salle : affiche de prévention, boîtier DAE, gel hydroalcoolique et horloge près de l'entrée.
            Sign(root, "Affiche_Gestes", new Vector3(room.xMin + 1.9f, 1.6f, room.yMax - 0.03f), 180f, new Vector3(0.8f, 1.1f, 0.02f),
                "GESTES\nQUI SAUVENT\n\nÉTOUFFEMENT\nClaques dans le dos\nCompressions", posterMat, darkTextColor: true);
            Sign(root, "Boitier_DAE", new Vector3(room.xMax - 0.1f, 1.35f, room.yMin + 0.9f), 90f, new Vector3(0.42f, 0.48f, 0.16f), "DAE", greenMat);
            Box(root, "Gel_Hydroalcoolique", new Vector3(1.7f, 1.2f, entranceFace + 0.06f), new Vector3(0.12f, 0.24f, 0.1f), whiteMat, false);
            Clock(root, new Vector3(-2f, 2.1f, entranceFace + 0.03f));
        }

        private static Material Emissive(string path, Color color, float intensity)
        {
            var mat = UrpMaterialFactory.Solid(path, color, 0.2f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color * intensity);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject Box(Transform parent, string name, Vector3 position, Vector3 size, Material mat, bool collider = true, float yaw = 0f)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        /// <param name="inward">Direction vers l'intérieur de la pièce (le mur commence sur la ligne from-to).</param>
        private static void WallTrim(Transform parent, Vector3 from, Vector3 to, Vector3 inward)
        {
            Vector3 mid = (from + to) / 2f;
            float length = (to - from).magnitude;
            bool alongX = Mathf.Abs((to - from).x) > 0.5f;
            Vector3 Size(float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
            Box(parent, "Soubassement", mid + inward * 0.008f + Vector3.up * 0.5f, Size(1.0f, 0.012f), wainscotMat, false);
            Box(parent, "Plinthe", mid + inward * 0.015f + Vector3.up * 0.06f, Size(0.12f, 0.025f), baseboardMat, false);
            Box(parent, "Liseré", mid + inward * 0.012f + Vector3.up * 1.0f, Size(0.04f, 0.02f), baseboardMat, false);
        }

        private static void Chair(Transform parent, Vector3 position, float yaw)
        {
            var chair = new GameObject("Siege_Attente").transform;
            chair.SetParent(parent, false);
            chair.position = position;
            chair.rotation = Quaternion.Euler(0f, yaw, 0f);
            Child(chair, "Assise", new Vector3(0f, 0.45f, 0f), new Vector3(0.5f, 0.06f, 0.48f), seatMat);
            Child(chair, "Dossier", new Vector3(0f, 0.75f, 0.22f), new Vector3(0.5f, 0.5f, 0.05f), seatMat);
            Child(chair, "Pied", new Vector3(0f, 0.21f, 0f), new Vector3(0.06f, 0.42f, 0.06f), metalMat);
            Child(chair, "Base", new Vector3(0f, 0.02f, 0f), new Vector3(0.45f, 0.03f, 0.4f), metalMat);
        }

        private static void Child(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        /// <summary>Plaque avec texte. yaw 0 : lisible depuis −z ; 180 : depuis +z ; ±90 : depuis ∓x.</summary>
        private static void Sign(Transform parent, string name, Vector3 position, float yaw, Vector3 size, string text, Material mat, bool darkTextColor = false)
        {
            var plate = Box(parent, name, position, size, mat, false, yaw);
            var label = new GameObject("Texte").AddComponent<TextMesh>();
            label.transform.SetParent(parent, false);
            label.transform.position = position + plate.transform.rotation * new Vector3(0f, 0f, -size.z / 2f - 0.005f);
            label.transform.rotation = plate.transform.rotation;
            label.text = text;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.fontSize = 96;
            int lines = text.Split('\n').Length;
            int longest = 1;
            foreach (var l in text.Split('\n')) longest = Mathf.Max(longest, l.Length);
            // Hauteur d'une ligne ≈ fontSize × characterSize / 10 ; on remplit ~80 % de la plaque.
            float byHeight = size.y * 0.8f / lines * 10f / label.fontSize;
            float byWidth = size.x * 0.85f / (longest * 0.55f) * 10f / label.fontSize;
            label.characterSize = Mathf.Min(byHeight, byWidth);
            label.color = darkTextColor ? new Color(0.1f, 0.15f, 0.2f) : Color.white;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var renderer = label.GetComponent<MeshRenderer>();
            if (renderer == null) renderer = label.gameObject.AddComponent<MeshRenderer>();
            if (font != null)
            {
                label.font = font;
                renderer.sharedMaterial = font.material;
            }
            label.name = name + "_Texte";

            // Même texte au dos de la plaque, pour qu'il ne soit jamais lu en miroir.
            var back = Object.Instantiate(label.gameObject, parent).GetComponent<TextMesh>();
            back.name = name + "_Texte_Dos";
            back.transform.position = position + plate.transform.rotation * new Vector3(0f, 0f, size.z / 2f + 0.005f);
            back.transform.rotation = plate.transform.rotation * Quaternion.Euler(0f, 180f, 0f);
        }

        private static void Clock(Transform parent, Vector3 position)
        {
            var face = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            face.name = "Horloge";
            Object.DestroyImmediate(face.GetComponent<Collider>());
            face.transform.SetParent(parent, false);
            face.transform.position = position;
            face.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            face.transform.localScale = new Vector3(0.34f, 0.015f, 0.34f);
            face.GetComponent<Renderer>().sharedMaterial = whiteMat;
            Box(parent, "Horloge_Aiguille_H", position + new Vector3(0.04f, 0f, 0.03f), new Vector3(0.09f, 0.015f, 0.006f), darkMat, false, 0f)
                .transform.rotation = Quaternion.Euler(0f, 0f, 20f);
            Box(parent, "Horloge_Aiguille_M", position + new Vector3(0f, 0.06f, 0.03f), new Vector3(0.012f, 0.13f, 0.006f), darkMat, false);
        }
    }
}
