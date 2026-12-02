using SleepyE5.MomentumKit;
using UnityEngine;

/// <summary>
/// 3D top-down sample. WASD or arrows move, Left Shift sprints. Try snapToEightDirections on the
/// motor.
/// </summary>
public sealed class BareSampleTopDown3D : MonoBehaviour
{
    public Vector3 spawn = new Vector3(0f, 1.2f, -5f);
    public float bodyRadius = 0.35f;
    public float bodyHeight = 1.5f;

    static readonly Color GroundColour = new Color(0.22f, 0.25f, 0.31f);
    static readonly Color CoverColour = new Color(0.61f, 0.36f, 0.90f);
    static readonly Color EdgeColour = new Color(0.18f, 0.75f, 0.44f);
    static readonly Color BodyColour = new Color(0.92f, 0.94f, 0.96f);

    void Start()
    {
        BuildScenery();
        BuildCamera(AddPlayer().transform);
    }

    GameObject AddPlayer()
    {
        GameObject go = new GameObject("Player");
        go.SetActive(false);
        go.transform.position = spawn;

        CharacterController controller = go.AddComponent<CharacterController>();
        controller.radius = bodyRadius;
        controller.height = bodyHeight;
        controller.center = new Vector3(0f, bodyHeight * 0.5f, 0f);
        controller.slopeLimit = 60f;
        controller.stepOffset = 0.4f;

        TopDownMotor3D motor = go.AddComponent<TopDownMotor3D>();
        go.AddComponent<Respawner>();
        go.SetActive(true);

        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        visual.name = "Body";
        Object.DestroyImmediate(visual.GetComponent<Collider>());
        visual.transform.SetParent(go.transform, false);
        visual.transform.localPosition = new Vector3(0f, bodyHeight * 0.5f, 0f);
        visual.transform.localScale = new Vector3(bodyRadius * 2f, bodyHeight * 0.5f, bodyRadius * 2f);
        visual.GetComponent<MeshRenderer>().sharedMaterial = BareLevel.Flat(BodyColour);

        // A nose, so the facing is visible.
        GameObject nose = BareLevel.Box("Nose", Vector3.zero, new Vector3(0.16f, 0.16f, 0.5f),
            CoverColour, BareLevel.ColliderKind.None);
        nose.transform.SetParent(visual.transform, false);
        nose.transform.localPosition = new Vector3(0f, 0.1f, 0.6f);

        return go;
    }

    void BuildScenery()
    {
        BareLevel.Box("Ground", new Vector3(0f, -0.5f, 0f), new Vector3(24f, 1f, 24f),
            GroundColour, BareLevel.ColliderKind.Box3D);

        BareLevel.Box("Cover", new Vector3(-3f, 0.7f, 1f), new Vector3(3f, 1.4f, 1.2f),
            CoverColour, BareLevel.ColliderKind.Box3D);
        BareLevel.Box("CoverTwo", new Vector3(4f, 0.7f, -2f), new Vector3(1.2f, 1.4f, 3.4f),
            CoverColour, BareLevel.ColliderKind.Box3D);
        BareLevel.Box("CoverThree", new Vector3(0f, 0.7f, 6f), new Vector3(4f, 1.4f, 1.2f),
            CoverColour, BareLevel.ColliderKind.Box3D);

        // A platform to fall off.
        BareLevel.Box("Deck", new Vector3(7f, 0.5f, 7f), new Vector3(5f, 1f, 5f),
            EdgeColour, BareLevel.ColliderKind.Box3D);

        // The map edge.
        BareLevel.Box("Boundary", new Vector3(0f, 1.5f, 12f), new Vector3(24f, 4f, 0.6f),
            CoverColour, BareLevel.ColliderKind.Box3D);
    }

    static void BuildCamera(Transform player)
    {
        GameObject go = new GameObject("Main Camera");
        go.tag = "MainCamera";
        Camera cam = go.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.05f, 0.06f, 0.09f);
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 200f;
        cam.fieldOfView = 45f;
        go.transform.rotation = Quaternion.Euler(55f, 0f, 0f);

        FollowCamera follow = go.AddComponent<FollowCamera>();
        follow.target = player;
        follow.offset = new Vector3(0f, 13f, -9f);
        follow.smoothing = 0f;
        follow.Snap();
    }
}
