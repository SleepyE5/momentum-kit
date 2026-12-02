using SleepyE5.MomentumKit;
using UnityEngine;

/// <summary>
/// 2D top-down sample. WASD or arrows move, Left Shift sprints. AddPlayer is the part to
/// copy.
/// </summary>
public sealed class BareSampleTopDown2D : MonoBehaviour
{
    public Vector2 spawn = new Vector2(-4f, 0f);
    public Vector2 bodySize = new Vector2(0.7f, 0.7f);

    static readonly Color FloorColour = new Color(0.13f, 0.15f, 0.19f);
    static readonly Color WallColour = new Color(0.61f, 0.36f, 0.90f);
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
        go.transform.position = new Vector3(spawn.x, spawn.y, 0f);

        go.AddComponent<Rigidbody2D>();

        go.AddComponent<BoxCollider2D>().size = bodySize;

        TopDownMotor2D motor = go.AddComponent<TopDownMotor2D>();

        go.SetActive(true);

        GameObject visual = BareLevel.Box("Body", Vector3.zero, new Vector3(bodySize.x, bodySize.y, 0.1f),
            BodyColour, BareLevel.ColliderKind.None);
        visual.transform.SetParent(go.transform, false);

        return go;
    }

    void BuildScenery()
    {
        BareLevel.Box("Floor", new Vector3(0f, 0f, 1f), new Vector3(20f, 16f, 0.1f),
            FloorColour, BareLevel.ColliderKind.None);

        BareLevel.Box("WallTop", new Vector3(0f, 8f, 0f), new Vector3(20f, 0.6f, 1f),
            WallColour, BareLevel.ColliderKind.Box2D);
        BareLevel.Box("WallBottom", new Vector3(0f, -8f, 0f), new Vector3(20f, 0.6f, 1f),
            WallColour, BareLevel.ColliderKind.Box2D);
        BareLevel.Box("WallLeft", new Vector3(-10f, 0f, 0f), new Vector3(0.6f, 16f, 1f),
            WallColour, BareLevel.ColliderKind.Box2D);
        BareLevel.Box("WallRight", new Vector3(10f, 0f, 0f), new Vector3(0.6f, 16f, 1f),
            WallColour, BareLevel.ColliderKind.Box2D);

        BareLevel.Box("Pillar", new Vector3(2f, 1f, 0f), new Vector3(1.6f, 1.6f, 1f),
            WallColour, BareLevel.ColliderKind.Box2D);
        BareLevel.Box("Doorway", new Vector3(-3f, -2f, 0f), new Vector3(0.3f, 4f, 1f),
            WallColour, BareLevel.ColliderKind.Box2D);
    }

    static void BuildCamera(Transform player)
    {
        GameObject go = new GameObject("Main Camera");
        go.tag = "MainCamera";
        Camera cam = go.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 6f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.05f, 0.06f, 0.09f);
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 100f;

        FollowCamera follow = go.AddComponent<FollowCamera>();
        follow.target = player;
        follow.Snap();
    }
}
