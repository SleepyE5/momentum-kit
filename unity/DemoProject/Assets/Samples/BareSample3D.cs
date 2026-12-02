using SleepyE5.MomentumKit;
using UnityEngine;

/// <summary>
/// 3D platformer sample. WASD or arrows run, Space jumps (hold for height), Left Shift dashes.
/// AddPlayer is the part to copy.
/// </summary>
public sealed class BareSample3D : MonoBehaviour
{
    [Tooltip("Leave empty for the defaults.")]
    public MotorConfig config;

    public Vector3 spawn = new Vector3(-2f, 1.6f, 0f);
    public float bodyRadius = 0.3f;
    public float bodyHeight = 1.6f;

    static readonly Color GroundColour = new Color(0.22f, 0.25f, 0.31f);
    static readonly Color LedgeColour = new Color(0.18f, 0.75f, 0.44f);
    static readonly Color WallColour = new Color(0.61f, 0.36f, 0.90f);
    static readonly Color BodyColour = new Color(0.92f, 0.94f, 0.96f);

    void Start()
    {
        BuildScenery();
        BuildCamera(AddPlayer().transform);
    }

    GameObject AddPlayer()
    {
        // The motor reads its config in Awake, so assign it before activating.
        GameObject go = new GameObject("Player");
        go.SetActive(false);
        go.transform.position = spawn;

        CharacterController controller = go.AddComponent<CharacterController>();
        controller.radius = bodyRadius;
        controller.height = bodyHeight;
        controller.center = new Vector3(0f, bodyHeight * 0.5f, 0f);
        controller.slopeLimit = 50f;
        controller.stepOffset = 0.3f;

        PlatformerMotor3D motor = go.AddComponent<PlatformerMotor3D>();
        motor.config = config;

        go.AddComponent<Respawner>();
        go.SetActive(true);

        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        visual.name = "Body";
        // The primitive comes with a collider the CharacterController would hit.
        Object.DestroyImmediate(visual.GetComponent<Collider>());
        visual.transform.SetParent(go.transform, false);
        visual.transform.localPosition = new Vector3(0f, bodyHeight * 0.5f, 0f);
        visual.transform.localScale = new Vector3(bodyRadius * 2f, bodyHeight * 0.5f, bodyRadius * 2f);
        visual.GetComponent<MeshRenderer>().sharedMaterial = BareLevel.Flat(BodyColour);

        return go;
    }

    void BuildScenery()
    {
        BareLevel.Box("Ground", new Vector3(0f, -0.5f, 0f), new Vector3(14f, 1f, 10f),
            GroundColour, BareLevel.ColliderKind.Box3D);
        BareLevel.Box("Pit", new Vector3(10f, -0.5f, 0f), new Vector3(6f, 1f, 10f),
            GroundColour, BareLevel.ColliderKind.Box3D);
        BareLevel.Box("Ledge", new Vector3(6f, 0.9f, 0f), new Vector3(2f, 0.6f, 4f),
            LedgeColour, BareLevel.ColliderKind.Box3D);
        BareLevel.Box("Wall", new Vector3(9f, 2f, 0f), new Vector3(0.8f, 6f, 6f),
            WallColour, BareLevel.ColliderKind.Box3D);
        BareLevel.Box("BackWall", new Vector3(0f, 2f, 5f), new Vector3(8f, 6f, 0.8f),
            WallColour, BareLevel.ColliderKind.Box3D);

        GameObject ramp = BareLevel.Box("Ramp", new Vector3(-5f, 0.6f, 0f), new Vector3(4f, 0.3f, 4f),
            LedgeColour, BareLevel.ColliderKind.Box3D);
        ramp.transform.rotation = Quaternion.Euler(0f, 0f, -14f);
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

        FollowCamera follow = go.AddComponent<FollowCamera>();
        follow.target = player;
        follow.offset = new Vector3(0f, 3.2f, -8.5f);
        follow.lookAtTarget = true;
        follow.lookOffset = Vector3.up * 0.6f;
        follow.Snap();
    }
}
