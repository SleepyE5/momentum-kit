using SleepyE5.MomentumKit;
using UnityEngine;

/// <summary>
/// First-person sample. WASD walks, Left Shift runs, Left Control crouches, Space jumps, Escape
/// frees the mouse. The camera must be a child of the body.
/// </summary>
public sealed class BareSampleFirstPerson : MonoBehaviour
{
    public Vector3 spawn = new Vector3(0f, 0.2f, 0f);
    public float bodyRadius = 0.3f;
    public float standHeight = 1.8f;
    public float eyeHeight = 1.6f;

    static readonly Color FloorColour = new Color(0.22f, 0.25f, 0.31f);
    static readonly Color CrateColour = new Color(0.18f, 0.75f, 0.44f);
    static readonly Color WallColour = new Color(0.61f, 0.36f, 0.90f);

    void Start()
    {
        BuildScenery();
        AddPlayer();

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void LateUpdate()
    {
        if (MotorInput.Pressed(KeyCode.Escape, PadButton.None))
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    GameObject AddPlayer()
    {
        GameObject go = new GameObject("Player");
        go.SetActive(false);
        go.transform.position = spawn;

        CharacterController controller = go.AddComponent<CharacterController>();
        controller.radius = bodyRadius;
        controller.height = standHeight;
        controller.center = new Vector3(0f, standHeight * 0.5f, 0f);
        controller.slopeLimit = 50f;
        controller.stepOffset = 0.3f;

        FirstPersonMotor3D motor = go.AddComponent<FirstPersonMotor3D>();
        motor.standHeight = standHeight;
        motor.viewCamera = BuildCamera(go.transform);

        go.AddComponent<Respawner>();
        go.SetActive(true);
        return go;
    }

    Camera BuildCamera(Transform parent)
    {
        GameObject go = new GameObject("View Camera");
        go.tag = "MainCamera";
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, eyeHeight, 0f);

        Camera cam = go.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.05f, 0.06f, 0.09f);
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 200f;
        return cam;
    }

    void BuildScenery()
    {
        BareLevel.Box("Floor", new Vector3(0f, -0.5f, 0f), new Vector3(16f, 1f, 16f),
            FloorColour, BareLevel.ColliderKind.Box3D);

        BareLevel.Box("WallNorth", new Vector3(0f, 1.5f, 8f), new Vector3(16f, 4f, 0.5f),
            WallColour, BareLevel.ColliderKind.Box3D);
        BareLevel.Box("WallSouth", new Vector3(0f, 1.5f, -8f), new Vector3(16f, 4f, 0.5f),
            WallColour, BareLevel.ColliderKind.Box3D);
        BareLevel.Box("WallEast", new Vector3(8f, 1.5f, 0f), new Vector3(0.5f, 4f, 16f),
            WallColour, BareLevel.ColliderKind.Box3D);
        BareLevel.Box("WallWest", new Vector3(-8f, 1.5f, 0f), new Vector3(0.5f, 4f, 16f),
            WallColour, BareLevel.ColliderKind.Box3D);

        // 0.4 is under the step offset and 0.7 is over it.
        BareLevel.Box("CrateLow", new Vector3(2.5f, 0.2f, 2.5f), new Vector3(1.6f, 0.4f, 1.6f),
            CrateColour, BareLevel.ColliderKind.Box3D);
        BareLevel.Box("CrateMid", new Vector3(4.2f, 0.35f, 4.2f), new Vector3(1.6f, 0.7f, 1.6f),
            CrateColour, BareLevel.ColliderKind.Box3D);
        BareLevel.Box("CrateHigh", new Vector3(5.9f, 0.6f, 5.9f), new Vector3(1.6f, 1.2f, 1.6f),
            CrateColour, BareLevel.ColliderKind.Box3D);
    }
}
