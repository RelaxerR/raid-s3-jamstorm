using System.Linq;
using UnityEditor;
using UnityEngine;
using SecondCatch.Application;
using SecondCatch.Boat;
using SecondCatch.Fishing;
using SecondCatch.UI;

// Разовый проход по порту HomeShallows (ГД 2026-12-09): коллайдеры деков, зона вдоль главного пирса,
// перенос спавна, клик-отплытие по Label, обнуление FishMarker, материал зубатки.
public static class PortReworkEditor
{
    private const string ScenePath = "Assets/_Project/Scenes/HomeShallows.unity";
    private const string PredatorMatPath = "Assets/_Project/Art/Materials/FishPredator.mat";
    private const float ZoneWidth = 5f;

    [MenuItem("Second Catch/Port/Пересобрать порт (зона, спавн, коллайдеры)")]
    public static void Rework()
    {
        var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(ScenePath);
        var log = new System.Text.StringBuilder();
        var all = Resources.FindObjectsOfTypeAll<Transform>();
        System.Func<string, Transform> find = n => all.FirstOrDefault(t => t.name == n && t.gameObject.scene == scene);

        var predator = AssetDatabase.LoadAssetAtPath<Material>(PredatorMatPath);
        int coastLayer = LayerMask.NameToLayer("VoyageCoast");

        // 1. Деки: коллайдеры, PortBuilding, слой VoyageCoast.
        Transform mainDeck = null;
        foreach (var deckName in new[] { "Пирс_главный_deck", "Пирс_западный_deck", "Причал_восточный_deck" })
        {
            var deck = find(deckName);
            if (deck == null) { log.AppendLine($"MISSING deck {deckName}"); continue; }
            if (deckName == "Пирс_главный_deck") mainDeck = deck;
            var renderer = deck.GetComponentInChildren<Renderer>();
            Bounds world = renderer != null ? renderer.bounds : new Bounds(deck.position, Vector3.one);
            log.AppendLine($"deck {deckName}: pos={deck.position} rot={deck.rotation.eulerAngles} bounds={world}");
            if (coastLayer >= 0) deck.gameObject.layer = coastLayer;
            if (deck.GetComponent<PortBuilding>() == null)
            {
                var pb = deck.gameObject.AddComponent<PortBuilding>();
                new SerializedObject(pb).FindProperty("_service").enumValueIndex = (int)PortService.Pier;
            }
            bool hasSolid = deck.GetComponents<Collider>().Any(c => !c.isTrigger);
            if (!hasSolid)
            {
                Bounds local = LocalBounds(deck);
                var box = deck.gameObject.AddComponent<BoxCollider>();
                box.center = local.center;
                box.size = local.size;
                log.AppendLine($"  added BoxCollider center={local.center} size={local.size}");
            }
            else log.AppendLine("  solid collider already present");
        }

        // 2. Зона швартовки вдоль главного дека со стороны моря + спавн лодки.
        var zone = Object.FindAnyObjectByType<PortZone>();
        var waves = Object.FindAnyObjectByType<WaveController>();
        if (mainDeck != null && zone != null)
        {
            var so = new SerializedObject(zone);
            so.FindProperty("_pierDeck").objectReferenceValue = mainDeck;
            so.ApplyModifiedPropertiesWithoutUndo();

            Bounds b = mainDeck.GetComponentInChildren<Renderer>().bounds;
            Vector3 island = waves != null ? waves.Center : Vector3.zero;
            Vector3 axis = b.size.x >= b.size.z ? Vector3.right : Vector3.forward;
            Vector3 sea = Vector3.Cross(Vector3.up, axis);
            Vector3 toDeck = Vector3.ProjectOnPlane(b.center - island, Vector3.up);
            if (Vector3.Dot(sea, toDeck) < 0f) sea = -sea;
            if (sea.sqrMagnitude < 0.001f) sea = Vector3.forward;
            sea.Normalize();
            float length = Mathf.Max(b.size.x, b.size.z);
            float halfWidth = Mathf.Min(b.size.x, b.size.z) * 0.5f;
            Vector3 zonePos = new Vector3(b.center.x, 1.69f, b.center.z) + sea * (halfWidth + ZoneWidth * 0.5f);
            zone.transform.position = zonePos;
            zone.transform.rotation = Quaternion.LookRotation(sea);
            var box = zone.GetComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = new Vector3(length, 6f, ZoneWidth);
            log.AppendLine($"zone: pos={zonePos} seaDir={sea} length={length:F2} deckBounds={b}");

            var boat = Object.FindAnyObjectByType<BoatController>();
            if (boat != null)
            {
                Vector3 delta = zonePos - boat.transform.position;
                boat.transform.position = zonePos;
                boat.transform.rotation = Quaternion.LookRotation(sea);
                var player = Object.FindAnyObjectByType<SecondCatch.Player.PlayerController>();
                if (player != null && !player.transform.IsChildOf(boat.transform))
                    player.transform.position += delta;
                log.AppendLine($"boat moved to {zonePos}, yaw={Quaternion.LookRotation(sea).eulerAngles.y:F1}");
            }
            var respawn = find("BoatRespawnPoint");
            if (respawn != null) respawn.position = zonePos;
        }
        else log.AppendLine($"MISSING mainDeck={mainDeck == null} zone={zone == null}");

        // 3. Label «В рейс»: коллайдер для клика + метка отплытия.
        var pierBuilding = Object.FindObjectsByType<PortBuilding>()
            .FirstOrDefault(p => p.Service == PortService.Pier && p.name == "Причал");
        if (pierBuilding != null)
        {
            var label = pierBuilding.GetComponentsInChildren<TextMesh>(true)
                .FirstOrDefault(t => t.text == "В рейс");
            if (label != null)
            {
                var lr = label.GetComponent<Renderer>();
                Bounds lb = lr != null ? lr.bounds : new Bounds(label.transform.position, new Vector3(2f, 0.5f, 0.2f));
                if (label.GetComponent<Collider>() == null)
                {
                    var box = label.gameObject.AddComponent<BoxCollider>();
                    box.center = label.transform.InverseTransformPoint(lb.center);
                    box.size = lb.size + new Vector3(0.5f, 0.4f, 0.5f);
                }
                if (label.GetComponent<PortDepartureLabel>() == null)
                    label.gameObject.AddComponent<PortDepartureLabel>();
                log.AppendLine($"label 'В рейс' at {label.transform.position}: collider + PortDepartureLabel");
            }
            else log.AppendLine("MISSING label 'В рейс'");
        }
        else log.AppendLine("MISSING Причал building");

        // 4. FishMarker1-6: ротации в ноль.
        int zeroed = 0;
        foreach (var t in all)
            if (t.gameObject.scene == scene && t.name.StartsWith("FishMarker"))
            {
                t.localRotation = Quaternion.identity;
                zeroed++;
            }
        log.AppendLine($"FishMarker rotations zeroed: {zeroed}");

        // 5. Материал зубатки: палуба, бочки, косяки 8/11/13/15.
        if (predator != null)
        {
            foreach (var deckCatch in Object.FindObjectsByType<DeckCatch>(FindObjectsInactive.Include))
            {
                var so = new SerializedObject(deckCatch);
                so.FindProperty("_predatorMaterial").objectReferenceValue = predator;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            foreach (var hold in Object.FindObjectsByType<CargoHold>(FindObjectsInactive.Include))
            {
                var so = new SerializedObject(hold);
                so.FindProperty("_predatorMaterial").objectReferenceValue = predator;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            foreach (var schoolName in new[] { "RouteSchool8", "RouteSchool11", "RouteSchool13", "RouteSchool15" })
            {
                var school = find(schoolName);
                var comp = school != null ? school.GetComponent<FishSchool>() : null;
                if (comp == null) { log.AppendLine($"MISSING school {schoolName}"); continue; }
                var so = new SerializedObject(comp);
                so.FindProperty("_markerMaterial").objectReferenceValue = predator;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            log.AppendLine("predator material wired");
        }
        else log.AppendLine("MISSING FishPredator.mat");

        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
        System.IO.File.WriteAllText(@"C:\Users\Пользователь\Desktop\Raid3\raid-s3-jamstorm\.qwen\tmp\port_rework_log.txt", log.ToString());
        Debug.Log("PortRework done:\n" + log);
    }

    private static Bounds LocalBounds(Transform root)
    {
        Bounds local = new Bounds(root.InverseTransformPoint(root.position), Vector3.zero);
        bool any = false;
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null || mf.GetComponent<MeshRenderer>() == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = mb.center + Vector3.Scale(mb.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                local.Encapsulate(root.InverseTransformPoint(mf.transform.TransformPoint(corner)));
                any = true;
            }
        }
        return any ? local : new Bounds(Vector3.zero, Vector3.one);
    }
}
