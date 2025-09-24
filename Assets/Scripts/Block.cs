using NUnit.Framework.Internal;
using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static UnityEngine.GraphicsBuffer;


public class Block : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler
{
    public enum HexDir
    {
        NE, N, NW, SW, S, SE
    }

    [SerializeField] private GameObject[] neighbors = new GameObject[6];
    public string blockType;

    [SerializeField] private float dragMinDistance = 10f;
    [SerializeField] private float swapDuration = 0.15f;
    [SerializeField] private AnimationCurve ease = AnimationCurve.EaseInOut(0, 0, 1, 1);

    [SerializeField] private LayerMask tileLayer;
    [SerializeField] Camera raycam;

    private Vector2 startPressPos;
    private RectTransform rt;
    private Collider2D coll;           // 자기 콜라이더

    private bool isMoving;            // 이 블럭 애니메이션 중
    private bool hasSwappedThisDrag;   // 이번 드래그에서 이미 스왑 시도했는가

    private static readonly float TAN30 = 0.57735026919f;


    private static readonly Vector2[] DIR =
    {
        new(0.8660254f, 0.5f),  // NE
        new(0f, 1f),            // N
        new(-0.8660254f, 0.5f), // NW
        new(-0.8660254f,-0.5f), // SW
        new(0f,-1f),            // S
        new(0.8660254f,-0.5f),  // SE
    };

    public static Vector2 GetHexDirVector2(HexDir dir) { return DIR[(int)dir]; }

    public RectTransform GetRectTransform => rt;

    void Awake()
    {
        rt = GetComponent<RectTransform>();
        coll = GetComponent<Collider2D>();
        if (!raycam) raycam = Camera.main;
    }
    public void SetBlockTexture(string token)
    {
        blockType = token;
        var image = gameObject.GetComponent<Image>();
        if (!image) return;

        switch (token)
        {
            case "g": image.sprite = Resources.Load<Sprite>("Textures/Block_g"); break;
            case "b": image.sprite = Resources.Load<Sprite>("Textures/Block_o"); break; //파란색 텍스처없어서 오렌지로 대체함
            case "r": image.sprite = Resources.Load<Sprite>("Textures/Block_r"); break;
            case "y": image.sprite = Resources.Load<Sprite>("Textures/Block_y"); break;
            case "pp": image.sprite = Resources.Load<Sprite>("Textures/Block_pp"); break;
            case "p": image.sprite = Resources.Load<Sprite>("Textures/Block_p"); break;
        }
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        hasSwappedThisDrag = false;
        //throw new System.NotImplementedException();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (isMoving) return;
        startPressPos = eventData.position;
        hasSwappedThisDrag = false;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (isMoving || hasSwappedThisDrag) return;

        Vector2 delta = eventData.position - startPressPos;
        if (delta.sqrMagnitude < dragMinDistance * dragMinDistance) return;

        HexDir dir = ScreenDeltaToHexDir(delta);

        GameObject otherObject = GetAdjacentBlockByMouse(eventData);
        if (otherObject == null) return;
        Block other = otherObject.GetComponent<Block>();
        if (other == null)
        {
            Debug.Log("Select JackBlock");
            return;
        }

        hasSwappedThisDrag = true;

        // 레이 재히트 방지
        if (coll) coll.enabled = false;
        if (other.coll) other.coll.enabled = false;

        isMoving = true;
        other.isMoving = true;

        Vector2 from = rt.anchoredPosition;
        Vector2 to = other.rt.anchoredPosition;
        float dist = Vector2.Distance(from, to);

        //인접한 거리아닌데도 교환되는 버그 있음
        //Debug.Log(BoardManager.NeigborDist);
        //if (dist > BoardManager.NeigborDist) return;

        StartCoroutine(SwapBlock(this, other));
    }

    public List<HashSet<Block>> CollectMatchesAroundSelf()
    {
        var result = new List<HashSet<Block>>();

        void TryCollect(HexDir a, HexDir b)
        {
            var set = new HashSet<Block>();
            CountDir(this, DIR[(int)a], set);
            CountDir(this, DIR[(int)b], set);
            if (set.Count >= 3) result.Add(set);
        }

        TryCollect(HexDir.NE, HexDir.SW);
        TryCollect(HexDir.N, HexDir.S);
        TryCollect(HexDir.NW, HexDir.SE);

        return result;
    }

    public IEnumerable<GameObject> FindAdjacentJacks()
    {
        var result = new HashSet<GameObject>();

        float d = BoardManager.NeigborDist;     // 한 칸 거리
        float r = d;                    // 칸 중심 근처만 잡는 작은 반경

        Vector2 center = rt.TransformPoint(rt.rect.center);

        var hits = Physics2D.OverlapCircleAll(center, r); // 레이어 굳이 제한 X
        const float MIN = 0.72f;
        const float MAX = 1.28f;
        for (int i = 0; i < hits.Length; ++i)
        {
            var col = hits[i];
            var go = hits[i].gameObject;
            if (go.CompareTag("Jack"))
            {
                float dist = Vector2.Distance((Vector2)col.bounds.center, center);
                if (dist >= d * MIN && dist <= d * MAX)
                    result.Add(go);             
            }
        }

        return result;
    }



    private bool IsMatch(Block block)
    {
        HashSet<Block> matched = new HashSet<Block>();

        CountDir(block, DIR[(int)HexDir.NE], matched);
        CountDir(block, DIR[(int)HexDir.SW], matched);
        int lineAntiDiag = matched.Count;
        if (lineAntiDiag >= 3)
        {
            BoardManager.Instance.DestroyBlock(matched);
            return true;
        }
        else matched.Clear();

        CountDir(block, DIR[(int)HexDir.N], matched);
        CountDir(block, DIR[(int)HexDir.S], matched);
        int lineCol = matched.Count;
        if (lineCol >= 3)
        {
            BoardManager.Instance.DestroyBlock(matched);
            return true;
        }
        else matched.Clear();

        CountDir(block, DIR[(int)HexDir.NW], matched);
        CountDir(block, DIR[(int)HexDir.SE], matched);
        int lineDiag = matched.Count;
        if (lineDiag >= 3)
        {
            BoardManager.Instance.DestroyBlock(matched);
            return true;
        }
        else matched.Clear();

        return false;
    }

    private void CountDir(Block start, Vector2 dir, in HashSet<Block> matched)
    {

        Block curr = start;
        matched.Add(curr);
        for (int i = 0; i < 10; ++i)
        {
            Block next = FindNextNeighbor(curr, dir);
            if (next == null) break;
            if (next.blockType != start.blockType) break;
            matched.Add(next);

            curr = next;
        }

    }

    public Block FindNextNeighbor(Block from, Vector2 dir)
    {
        Vector2 origin = from.coll.bounds.center;

        float step = 80f;
        float dist = step * 1.25f;

        var hits = Physics2D.RaycastAll(origin, dir, dist, tileLayer);
        if (hits == null || hits.Length == 0) return null;

        Block neighbor = null;
        foreach (var hit in hits)
        {
            if (hit.collider == from.coll) continue;
            neighbor = hit.collider.GetComponent<Block>();
            if (neighbor != null) break;
        }

        return neighbor;
    }



    private IEnumerator SwapBlock(Block a, Block b)
    {
        Vector2 aStart = a.rt.anchoredPosition;
        Vector2 bStart = b.rt.anchoredPosition;
        Vector2 aTarget = bStart;
        Vector2 bTarget = aStart;

        yield return MoveBlocks(a, b, aStart, aTarget, bStart, bTarget, swapDuration);

        bool match = IsMatch(a) || IsMatch(b);

        if (!match)
        {
            yield return null;
            yield return MoveBlocks(a, b, aTarget, aStart, bTarget, bStart, swapDuration * 1.1f);
        }


        if (a.coll) a.coll.enabled = true;
        if (b.coll) b.coll.enabled = true;

        a.isMoving = false;
        b.isMoving = false;
    }
    private IEnumerator MoveBlocks(Block a, Block b, Vector2 aFrom, Vector2 aTo, Vector2 bFrom, Vector2 bTo, float duration)
    {
        float t = 0f;

        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(duration, 0.0001f);
            float e = ease.Evaluate(Mathf.Clamp01(t));
            a.rt.anchoredPosition = Vector2.Lerp(aFrom, aTo, e);
            b.rt.anchoredPosition = Vector2.Lerp(bFrom, bTo, e);
            yield return null;
        }

        a.rt.anchoredPosition = aTo;
        b.rt.anchoredPosition = bTo;
    }

    private HexDir ScreenDeltaToHexDir(Vector2 delta)
    {
        float dx = delta.x;
        float dy = delta.y;

        //수평일경우
        if (Mathf.Abs(dy) < 1e-5f)
        {
            return (dx >= 0f) ? HexDir.SE : HexDir.SW;
        }

        if (dy > 0f) //상단
        {
            if (Mathf.Abs(dx) <= TAN30 * dy) return HexDir.N;
            return (dx > 0f) ? HexDir.NE : HexDir.NW;
        }
        else //하단
        {
            float ady = -dy;
            if (Mathf.Abs(dx) <= TAN30 * ady) return HexDir.S;
            return (dx > 0f) ? HexDir.SE : HexDir.SW;
        }
    }

    public GameObject GetAdjacentBlockByMouse(PointerEventData eventData)
    {
        var results = new List<RaycastResult>();
        EventSystem.current.RaycastAll(eventData, results);
        Debug.Log(results.Count);
        if (results.Count == 0) return null;

        GameObject pick = null;
        Vector2 myCenter = coll.bounds.center;

        foreach (var r in results)
        {
            if (!r.gameObject) continue;
            if (r.gameObject == gameObject) continue;             // 자기 자신 제외
            pick = r.gameObject;
            break; // 맨 위에 있는 것 하나만
        }
        if (!pick) return null;



        return pick;
    }

    private static IEnumerable<Vector2> GetAllHexDirs()
    {
        // Block.DIR 배열을 그대로 쓰면 됩니다. (NE, N, NW, SW, S, SE)
        return new[] {
        GetHexDirVector2(HexDir.NE),
        GetHexDirVector2(HexDir.N),
        GetHexDirVector2(HexDir.NW),
        GetHexDirVector2(HexDir.SW),
        GetHexDirVector2(HexDir.S),
        GetHexDirVector2(HexDir.SE),
    };
    }
}


