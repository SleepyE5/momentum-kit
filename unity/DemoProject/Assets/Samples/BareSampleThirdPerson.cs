using SleepyE5.MomentumKit;
using UnityEngine;

/// <summary>
/// Third-person sample. WASD runs relative to the camera, Left Shift sprints, Space jumps, the mouse
/// orbits.
/// </summary>
public sealed class BareSampleThirdPerson : MonoBehaviour
{
    public Vector3 spawn = new Vector3(-4f, 1.2f, 0f);
    public float bodyRadius = 0.3f;
    public float bodyHeight = 1.7f;

    static readonly Color GroundColour = new Color(0.22f, 0.25f, 0.31f);
    static readonly Color LedgeColour = new Color(0.18f, 0.75f, 0.44f);
    static readonly Color WallColour = new Color(0.61f, 0.36f, 0.90f);
    static readonly Color BodyColour = new Color(0.92f, 0.94f, 0.96f);

    void Start()
    {
        BuildScenery();

        GameObject go = new GameObject("Player");
        go.SetActive(false);
        go.transform.position = spawn;

        CharacterController controller = go.AddComponent<CharacterController>();
        controller.radius = bodyRadius;
        controller.height = bodyHeight;
        controller.center = new Vector3(0f, bodyHeight * 0.5f, 0f);
        controller.slopeLimit = 50f;
        controller.stepOffset = 0.3f;

        ThirdPersonMotor3D motor = go.AddComponent<ThirdPersonMotor3D>();

        // The orbit starts from the camera's pose, so set it before activating.
        Camera cam = BuildCamera(go.transform.position + new Vector3(0f, 2.4f, -5.5f));
        motor.viewCamera = cam;
        cam.transform.LookAt(go.transform.position + Vector3.up * 1.2f);

        go.AddComponent<Respawner>();
        go.SetActive(true);

        AddBodyVisual(go);
    }

    void AddBodyVisual(GameObject parent)
    {
        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        visual.name = "Body";

        // The primitive comes with a collider the CharacterController would hit.
        Object.DestroyImmediate(visual.GetComponent<Collider>());
        visual.transform.SetParent(parent.transform, false);
        visual.transform.localPosition = new Vector3(0f, bodyHeight * 0.5f, 0f);
        visual.transform.localScale = new Vector3(bodyRadius * 2f, bodyHeight * 0.5f, bodyRadius * 2f);
        visual.GetComponent<MeshRenderer>().sharedMaterial = BareLevel.Flat(BodyColour);

        // A nose, so the facing is visible.
        GameObject nose = BareLevel.Box("Nose", Vector3.zero, new Vector3(0.14f, 0.14f, 0.42f),
            WallColour, BareLevel.ColliderKind.None);
        nose.transform.SetParent(visual.transform, false);
        nose.transform.localPosition = new Vector3(0f, 0.1f, 0.62f);
    }

    void BuildScenery()
    {
        BareLevel.Box("Ground", new Vector3(0f, -0.5f, 0f), new Vector3(22f, 1f, 18f),
            GroundColour, BareLevel.ColliderKind.Box3D);
        BareLevel.Box("Ledge", new Vector3(5f, 0.9f, 2f), new Vector3(3f, 0.6f, 5f),
            LedgeColour, BareLevel.ColliderKind.Box3D);
        BareLevel.Box("Wall", new Vector3(10f, 2f, -3f), new Vector3(0.8f, 6f, 8f),
            WallColour, BareLevel.ColliderKind.Box3D);

        GameObject ramp = BareLevel.Box("Ramp", new Vector3(-6f, 0.9f, 2f), new Vector3(6f, 0.3f, 4f),
            LedgeColour, BareLevel.ColliderKind.Box3D);
        ramp.transform.rotation = Quaternion.Euler(0f, 0f, -12f);
    }

    static Camera BuildCamera(Vector3 at)
    {
        GameObject go = new GameObject("Main Camera");
        go.tag = "MainCamera";
        Camera cam = go.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.05f, 0.06f, 0.09f);
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 200f;
        go.transform.position = at;
        return cam;
    }
}
