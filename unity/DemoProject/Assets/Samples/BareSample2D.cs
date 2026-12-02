using SleepyE5.MomentumKit;
using UnityEngine;

/// <summary>
/// 2D platformer sample. A/D or arrows run, Space jumps (hold for height), Left Shift dashes.
/// AddPlayer is the part to copy.
/// </summary>
public sealed class BareSample2D : MonoBehaviour
{
    [Tooltip("Leave empty for the defaults.")]
    public MotorConfig config;

    public Vector2 playerSize = new Vector2(0.6f, 1.4f);
    public Vector2 spawn = new Vector2(-2f, 1.2f);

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

        Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        go.AddComponent<BoxCollider2D>().size = playerSize;

        PlatformerMotor2D motor = go.AddComponent<PlatformerMotor2D>();
        motor.config = config;
        go.AddComponent<Respawner>();
        go.SetActive(true);

        GameObject visual = BareLevel.Box("Body", Vector3.zero,
            new Vector3(playerSize.x, playerSize.y, 0.4f), BodyColour, BareLevel.ColliderKind.None);
        visual.transform.SetParent(go.transform, false);

        return go;
    }

    void BuildScenery()
    {
        BareLevel.Box("FloorLeft", new Vector3(-3f, -0.5f, 0f), new Vector3(6f, 1f, 1.2f),
            GroundColour, BareLevel.ColliderKind.Box2D);
        BareLevel.Box("FloorRight", new Vector3(6.5f, -0.5f, 0f), new Vector3(7f, 1f, 1.2f),
            GroundColour, BareLevel.ColliderKind.Box2D);
        BareLevel.Box("Ledge", new Vector3(2.6f, 0.9f, 0f), new Vector3(1.8f, 0.6f, 1.2f),
            LedgeColour, BareLevel.ColliderKind.Box2D);
        BareLevel.Box("Wall", new Vector3(9.5f, 1.5f, 0f), new Vector3(0.8f, 5f, 1.2f),
            WallColour, BareLevel.ColliderKind.Box2D);

        GameObject ramp = BareLevel.Box("Ramp", new Vector3(-4.6f, 0.15f, 0f), new Vector3(3f, 0.3f, 1.2f),
            LedgeColour, BareLevel.ColliderKind.Box2D);
        ramp.transform.rotation = Quaternion.Euler(0f, 0f, -20f);

        GameObject platform = BareLevel.Box("OneWay", new Vector3(6f, 1.8f, 0f), new Vector3(2f, 0.2f, 1.2f),
            LedgeColour, BareLevel.ColliderKind.Box2D);
        platform.GetComponent<BoxCollider2D>().usedByEffector = true;
        platform.AddComponent<PlatformEffector2D>().useOneWay = true;
    }

    static void BuildCamera(Transform player)
    {
        GameObject go = new GameObject("Main Camera");
        go.tag = "MainCamera";
        Camera cam = go.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 4f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.05f, 0.06f, 0.09f);

        FollowCamera follow = go.AddComponent<FollowCamera>();
        follow.target = player;
        follow.Snap();
    }
}
