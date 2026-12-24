using UnityEngine;
using UnityEngine.InputSystem;
using System;

public class InputManager : MonoBehaviour
{
    [SerializeField] private Camera cam;


    BoardCameraController navigation;
    Vector2 origin,previous;
    float distance;
    int fingers;
    bool dragging,blocked,usingTouch;

    static readonly System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult> uiHits=new();
    public static bool OverControl(Vector2 position)
    {
        var events=UnityEngine.EventSystems.EventSystem.current;
        if (!events) return false;
        var pointer=new UnityEngine.EventSystems.PointerEventData(events) { position=position };
        events.RaycastAll(pointer,uiHits);
        foreach(var hit in uiHits)
            if (hit.module is UnityEngine.UI.GraphicRaycaster &&
                (hit.gameObject.GetComponentInParent<UnityEngine.UI.Selectable>() ||
                 UnityEngine.EventSystems.ExecuteEvents.GetEventHandler<UnityEngine.EventSystems.IPointerClickHandler>(hit.gameObject)))
                return true;
        return false;
    }

    void OnDisable() { fingers=0; usingTouch=false; }

    void Update()
    {
        var game=GameManager.Instance;
        if (!cam || Time.timeScale<=0 || (game && (game.IsGameOver || game.IsLevelCompleted)))
        {
            fingers=0;
            return;
        }
        if (!navigation) navigation=FindFirstObjectByType<BoardCameraController>();
        var screen=Touchscreen.current;
        int count=0;
        Vector2 first=default,second=default;
        if (screen!=null)
        {
            foreach(var touch in screen.touches)
            {
                if (!touch.press.isPressed) continue;
                if (count==0) first=touch.position.ReadValue();
                else if (count==1) second=touch.position.ReadValue();
                count++;
            }
        }
        if (count>0)
        {
            if (!usingTouch) fingers=0;
            usingTouch=true;
            Gesture(count,first,second);
            return;
        }
        if (!usingTouch && screen!=null && screen.primaryTouch.press.wasPressedThisFrame &&
            screen.primaryTouch.press.wasReleasedThisFrame)
        {
            usingTouch=true;
            Gesture(1,screen.primaryTouch.startPosition.ReadValue(),default);
        }
        if (usingTouch)
        {
            if (screen!=null && screen.primaryTouch.phase.ReadValue()==UnityEngine.InputSystem.TouchPhase.Ended)
                Release(screen.primaryTouch.position.ReadValue());
            fingers=0;
            usingTouch=false;
            return;
        }
        var mouse=Mouse.current;
        if (mouse==null) return;
        Vector2 cursor=mouse.position.ReadValue();
        if (mouse.leftButton.wasPressedThisFrame) Gesture(1,cursor,default);
        else if (mouse.leftButton.isPressed && fingers>0) Gesture(1,cursor,default);
        if (mouse.leftButton.wasReleasedThisFrame) Release(cursor);
    }

    float Threshold=>Mathf.Max(7f,Mathf.Min(Screen.width,Screen.height)*.012f);

    void Gesture(int count,Vector2 first,Vector2 second)
    {
        Vector2 center=count==1 ? first : (first+second)*.5f;
        float span=count==2 ? Vector2.Distance(first,second) : 0;
        if (count!=fingers)
        {
            if (fingers==0)
            {
                origin=first;
                dragging=false;
                blocked=OverControl(first);
            }
            if (count>1)
            {
                dragging=true;
                blocked|=count>2 || OverControl(first) || OverControl(second);
            }
            previous=center;
            fingers=count;
            distance=span;
            return;
        }
        if (blocked || !navigation) return;
        if (!dragging && Vector2.Distance(origin,first)<Threshold) return;
        dragging=true;
        navigation.Navigate(previous,center,distance>1 && span>1 ? span/distance : 1);
        previous=center;
        distance=span;
    }

    void Release(Vector2 position)
    {
        if (fingers==1 && !blocked && !dragging && Vector2.Distance(position,origin)<Threshold &&
            !OverControl(position)) TryHit(position);
        fingers=0;
    }

    private void TryHit(Vector2 screenPosition)
    {
        var game = GameManager.Instance;
        Domino guided = null;
        if (game && game.TutorialActive)
        {
            if (game.WaitingForTutorialHint) return;
            guided = FindFirstObjectByType<HintManager>()?.GuidedStarter;
            if (!guided) return;
        }
        Ray ray = cam.ScreenPointToRay(screenPosition);

        RaycastHit[] hits = Physics.RaycastAll(ray);

        Array.Sort(hits, (a, b) =>
            a.distance.CompareTo(b.distance));

        Debug.Log($"RAYCAST HITS: {hits.Length}");

        foreach (RaycastHit hit in hits)
        {
            Domino domino =
                hit.collider.GetComponentInParent<Domino>();

            if (domino == null || (guided && domino != guided))
                continue;

            DominoLine line = domino.ownerLine;

            Debug.Log(
                $"HIT: {domino.name} | " +
                $"HasStarted: {domino.HasStarted} | " +
                $"Standing: {domino.IsStanding()} | " +
                $"OwnerLine: {(line != null ? line.name : "NULL")} | " +
                $"IsFirst: {(line != null && domino == line.firstDomino)} | " +
                $"CanStartChain: {domino.canStartChain}"
            );

            if (domino.HasStarted)
                continue;

            if (!domino.IsStanding())
                continue;

            if (line == null)
                continue;

            if (domino != line.firstDomino)
            {
                Debug.Log("IGNORED: Not first domino");
                return;
            }

            Debug.Log("ATTEMPTING TO START LINE");

            if (line.WaitingForClearance()) return;
            bool started = line.TryStartLine();

            Debug.Log("START RESULT: " + started);

            if (started)
            {
                HintManager hint =
                    FindFirstObjectByType<HintManager>();

                if (hint != null)
                    hint.HideHint();

                return;
            }

            Debug.Log("WRONG MOVE - REGISTERING LIFE LOSS");

            if (GameManager.Instance != null)
            {
                GameManager.Instance.RegisterWrongMove();
            }
            else
            {
                Debug.LogError("GameManager.Instance is NULL");
            }

            return;
        }
    }

}