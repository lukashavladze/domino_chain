using UnityEngine;
using UnityEngine.InputSystem;

public class BoardCameraController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Camera targetCamera;
    [SerializeField] private Transform ground;

    [Header("Navigation")]
    [SerializeField] private float keyboardPanSpeed = 5f;
    [SerializeField, Min(.01f)] private float minZoom = 2f;
    Vector3 panOffset;
    Renderer deck;
    int viewLevel=-1;
    float returnTime, startViewScale;
    Vector3 startPan;
    [Header("90 Degree Orbit")]
    [SerializeField] private float rotationDuration = 0.35f;

    private bool isRotating;

    Renderer rim;
    float magnification=1f, fittedSize;
    Vector3 lastFrameSize;

    readonly Vector3[] uiCorners=new Vector3[4];
    readonly Vector2[] projected=new Vector2[8];

    // A projected box has edge normals perpendicular to its three local axes.
    // Along any separating axis, solve for the closest scale clearing a badge.
    float ClearOnAxis(Vector2 axis, Vector2 center, Vector2 halfSize)
    {
        if (Vector2.Dot(axis,center)<0) axis=-axis;
        float near=Vector2.Dot(axis,center)-Mathf.Abs(axis.x)*halfSize.x-Mathf.Abs(axis.y)*halfSize.y;
        if (near<=.00001f) return float.PositiveInfinity;
        float far=0;
        for(int i=0;i<8;i++) far=Mathf.Max(far,Vector2.Dot(projected[i],axis));
        return far/near;
    }

    public void FitHud(Vector2 screenSize,float scale,RectTransform[] controls)
    {
        if (!targetCamera || !targetCamera.orthographic || !ground || screenSize.y<1) return;
        if (!rim) rim=GameObject.Find("LuxuryFrame")?.GetComponent<Renderer>();
        if (!rim) return;
        var b=rim.localBounds;
        if (b.size.sqrMagnitude<.01f) return;
        var matrix=targetCamera.worldToCameraMatrix * Matrix4x4.Translate(panOffset) * rim.localToWorldMatrix;
        float required=minZoom;
        float padding=17*scale;
        Vector2 half=screenSize*.5f;
        for(int i=0;i<8;i++)
        {
            var sign=new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1);
            Vector2 p=matrix.MultiplyPoint3x4(b.center+Vector3.Scale(b.extents,sign));
            projected[i]=p*half.y;
            required=Mathf.Max(required,Mathf.Abs(projected[i].x)/Mathf.Max(1,half.x-padding));
            required=Mathf.Max(required,Mathf.Abs(projected[i].y)/Mathf.Max(1,half.y-padding));
        }
        foreach(var control in controls)
        {
            if (!control) continue;
            control.GetWorldCorners(uiCorners);
            Vector2 center=(Vector2)(uiCorners[0]+uiCorners[2])*.5f-half;
            Vector2 extent=(Vector2)(uiCorners[2]-uiCorners[0])*.5f+Vector2.one*padding;
            float fit=Mathf.Min(ClearOnAxis(Vector2.up,center,extent),ClearOnAxis(Vector2.right,center,extent));
            for(int j=1;j<=4;j*=2)
                fit=Mathf.Min(fit,ClearOnAxis(Vector2.Perpendicular(projected[j]-projected[0]),center,extent));
            if (!float.IsInfinity(fit)) required=Mathf.Max(required,fit);
        }
        // A new board starts at its HUD-safe fit, independent of the previous zoom.
        int level=GameManager.Instance ? GameManager.Instance.CurrentLevel : -1;
        if (lastFrameSize!=b.size || viewLevel!=level)
        {
            lastFrameSize=b.size;
            viewLevel=level;
            ResetView();
        }
        fittedSize=required;
        var game=GameManager.Instance;
        if (game && game.IsLevelCompleted && magnification>1f)
        {
            // Interpolate the visible board area and pan together, independently of fall speed.
            const float duration=.55f;
            if (returnTime==0f)
            {
                startViewScale=1f/magnification;
                startPan=panOffset;
            }
            returnTime+=Time.unscaledDeltaTime;
            float t=Mathf.SmoothStep(0f,1f,returnTime/duration);
            magnification=1f/Mathf.Lerp(startViewScale,1f,t);
            var offset=Vector3.Lerp(startPan,Vector3.zero,t);
            transform.position+=offset-panOffset;
            panOffset=offset;
            if (returnTime>=duration) ResetView();
        }
        else returnTime=0f;
        targetCamera.orthographicSize=Mathf.Max(minZoom,fittedSize/magnification);
    }

    private void Awake()
    {
        if (!targetCamera) targetCamera=Camera.main;
    }

#if UNITY_EDITOR
    // Device Simulator translates clicks to touch and disables the player mouse.
    // Capture its editor wheel only in that window, never in a player build.
    UnityEngine.UIElements.VisualElement simulatorRoot;

    void TrackSimulator()
    {
        var window=UnityEditor.EditorWindow.mouseOverWindow;
        var root=window && window.GetType().Name.Contains("Simulator") &&
            (Mouse.current==null || !Mouse.current.enabled) ? window.rootVisualElement : null;
        if (root==simulatorRoot) return;
        DetachSimulator();
        simulatorRoot=root;
        simulatorRoot?.RegisterCallback<UnityEngine.UIElements.WheelEvent>(
            SimulatorWheel,UnityEngine.UIElements.TrickleDown.TrickleDown);
    }

    void SimulatorWheel(UnityEngine.UIElements.WheelEvent evt)
    {
        if (!targetCamera || Mathf.Abs(evt.delta.y)<.001f) return;
        var center=targetCamera.pixelRect.center;
        Navigate(center,center,Mathf.Pow(1.18f,-Mathf.Sign(evt.delta.y)));
    }

    void DetachSimulator()
    {
        simulatorRoot?.UnregisterCallback<UnityEngine.UIElements.WheelEvent>(
            SimulatorWheel,UnityEngine.UIElements.TrickleDown.TrickleDown);
        simulatorRoot=null;
    }

    void OnDisable() => DetachSimulator();
#endif
    private void Update()
    {
        var game=GameManager.Instance;
        if (!targetCamera || !targetCamera.orthographic || !ground || Time.timeScale<=0 ||
            (game && (game.IsGameOver || game.IsLevelCompleted || game.TutorialActive))) return;
#if UNITY_EDITOR
        TrackSimulator();
#endif
        HandleRotationInput();
        if (isRotating) return;
        var mouse=Mouse.current;
        if (mouse!=null && mouse.enabled)
        {
            float scroll=mouse.scroll.ReadValue().y;
            var cursor=mouse.position.ReadValue();
            if (Mathf.Abs(scroll)>.01f && !InputManager.OverControl(cursor))
                Navigate(cursor, cursor, Mathf.Pow(1.18f,Mathf.Sign(scroll)));
        }
        var keys=Keyboard.current;
        if (keys==null) return;
        Vector2 center=targetCamera.pixelRect.center;
        if (keys.equalsKey.wasPressedThisFrame || keys.numpadPlusKey.wasPressedThisFrame)
            Navigate(center,center,1.18f);
        if (keys.minusKey.wasPressedThisFrame || keys.numpadMinusKey.wasPressedThisFrame)
            Navigate(center,center,1/1.18f);
        if (keys.homeKey.wasPressedThisFrame) ResetView();
        Vector2 move=Vector2.zero;
        if (keys.leftArrowKey.isPressed || keys.aKey.isPressed) move.x--;
        if (keys.rightArrowKey.isPressed || keys.dKey.isPressed) move.x++;
        if (keys.upArrowKey.isPressed || keys.wKey.isPressed) move.y++;
        if (keys.downArrowKey.isPressed || keys.sKey.isPressed) move.y--;
        if (magnification>1f && move!=Vector2.zero)
            Pan(panOffset+OnBoard(move.normalized)*keyboardPanSpeed*Time.unscaledDeltaTime);
    }

    Vector3 OnBoard(Vector2 delta)
    {
        var view=targetCamera.transform;
        var movement=view.right*delta.x+view.up*delta.y;
        if (Mathf.Abs(view.forward.y)<.001f) return Vector3.zero;
        return movement-view.forward*(movement.y/view.forward.y);
    }

    void Pan(Vector3 desired)
    {
        if (!targetCamera || !ground) return;
        if (!deck) deck=ground.GetComponentInChildren<Renderer>();
        if (!deck) return;
        var limit=deck.bounds.extents*Mathf.Clamp01((magnification-1)*1.25f);
        desired.x=Mathf.Clamp(desired.x,-limit.x,limit.x);
        desired.z=Mathf.Clamp(desired.z,-limit.z,limit.z);
        desired.y=0;
        transform.position+=desired-panOffset;
        panOffset=desired;
    }

    public void Navigate(Vector2 previous,Vector2 current,float ratio)
    {
        var game=GameManager.Instance;
        if (!isActiveAndEnabled || isRotating || !targetCamera || fittedSize<=0 ||
            Time.timeScale<=0 || (game && (game.IsGameOver || game.IsLevelCompleted || game.TutorialActive))) return;
        // A drag steers the camera. Preserve the focal point for pinch and wheel zoom.
        bool panOnly=Mathf.Approximately(ratio,1f);
        if (panOnly && magnification<=1f) return;
        float oldSize=targetCamera.orthographicSize;
        magnification=Mathf.Clamp(magnification*ratio,1,Mathf.Max(1,Mathf.Min(4,fittedSize/minZoom)));
        float newSize=fittedSize/magnification;
        var center=targetCamera.pixelRect.center;
        // Keep the board point beneath the fingers or cursor stationary while zooming.
        var delta=((previous-center)*oldSize-(current-center)*newSize)
            *(2f/Mathf.Max(1,targetCamera.pixelHeight));
        targetCamera.orthographicSize=newSize;
        if (ratio<1 && magnification<=1.001f) ResetView();
        else Pan(panOffset+OnBoard(panOnly ? -delta : delta));
    }

    void ResetView()
    {
        magnification=1;
        Pan(Vector3.zero);
        if (fittedSize>0) targetCamera.orthographicSize=fittedSize;
    }

    private void HandleRotationInput()
    {
        if (Keyboard.current == null)
            return;

        if (Keyboard.current.qKey.wasPressedThisFrame)
        {
            RotateLeft();
        }

        if (Keyboard.current.eKey.wasPressedThisFrame)
        {
            RotateRight();
        }
    }

    public void RotateLeft()
    {
        if (!isRotating)
            StartCoroutine(OrbitCamera(-90f));
    }

    public void RotateRight()
    {
        if (!isRotating)
            StartCoroutine(OrbitCamera(90f));
    }
    private System.Collections.IEnumerator OrbitCamera(float angle)
    {
        if (targetCamera == null || ground == null)
            yield break;

        isRotating = true;

        Renderer groundRenderer =
            ground.GetComponent<Renderer>();

        if (groundRenderer == null)
            groundRenderer =
                ground.GetComponentInChildren<Renderer>();

        if (groundRenderer == null)
        {
            isRotating = false;
            yield break;
        }

        // Board center in WORLD space.
        Vector3 center = groundRenderer.bounds.center;

        // Keep orbit horizontal.
        Vector3 startPosition = transform.position-panOffset;

        Vector3 horizontalOffset =
            new Vector3(
                startPosition.x - center.x,
                0f,
                startPosition.z - center.z
            );

        // Rotate position exactly 90 degrees around board.
        Vector3 rotatedOffset =
            Quaternion.AngleAxis(
                angle,
                Vector3.up
            ) * horizontalOffset;

        Vector3 targetPosition =
            new Vector3(
                center.x + rotatedOffset.x,
                startPosition.y,
                center.z + rotatedOffset.z
            );

        // IMPORTANT:
        // Preserve existing X tilt.
        Vector3 startEuler = transform.eulerAngles;

        float targetY =
            startEuler.y + angle;

        Quaternion startRotation =
            transform.rotation;

        Quaternion targetRotation =
            Quaternion.Euler(
                startEuler.x,
                targetY,
                startEuler.z
            );

        float elapsed = 0f;

        while (elapsed < rotationDuration)
        {
            elapsed += Time.deltaTime;

            float t =
                Mathf.Clamp01(
                    elapsed / rotationDuration
                );

            // Smooth start/end.
            t = t * t * (3f - 2f * t);

            transform.position =
                Vector3.Lerp(
                    startPosition,
                    targetPosition,
                    t
                )+panOffset;

            transform.rotation =
                Quaternion.Slerp(
                    startRotation,
                    targetRotation,
                    t
                );

            yield return null;
        }

        transform.position = targetPosition+panOffset;
        transform.rotation = targetRotation;

        isRotating = false;
    }
}