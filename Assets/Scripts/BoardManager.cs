using NUnit.Framework;
using System.Collections.Generic;
using UnityEngine.UI;
using UnityEngine;
using Newtonsoft.Json;
using static UnityEngine.GraphicsBuffer;
using UnityEngine.LightTransport;
using System.Collections;

[System.Serializable]
public class Board
{
    public string[][] board;
    public string[][] pool;
}

[System.Serializable]
public class BoardData
{
    public Board[] root;
}

public class BoardManager : MonoBehaviour
{
    #region Singleton
    public static BoardManager Instance { get; private set; }
    private void SingleTon()
    {
        Instance = this;
    }
    #endregion
    public static float NeigborDist { get; private set; }
    public const int BASIC_SCORE = 20;

    [Header("Prefab")]
    [SerializeField] private GameObject blockPrefab;
    [SerializeField] private GameObject jackBlockPrefab;

    [Header("RectTransform")]
    [SerializeField] private RectTransform blockContainer;

    [SerializeField] private List<RectTransform> anchors;
    [SerializeField] private List<RectTransform> createBlockLines;
    [SerializeField] private List<Vector2> anchorsLocalContainer;
    [SerializeField] private RectTransform neighborAnchorA;
    [SerializeField] private RectTransform neighborAnchorB;

    [Header("Game Info")]
    [SerializeField] private int score = 0;
    public int Score => score;

    private int[] boardStart;
    private BoardData mapData;
    private Vector2 southStepLocal;
    private const float AnchorSnapEps = 0.5f;

    public void IncreamentScore(int cnt) { score += cnt * BASIC_SCORE; }

    private void Awake()
    {
        SingleTon();
    }
    void Start()
    {
        TextAsset mapJson = Resources.Load<TextAsset>("Json/boardMap");
        mapData = JsonConvert.DeserializeObject<BoardData>(mapJson.text);

        InitializeBoard(mapData.root[0].board);
    }
    public void DestroyBlock(HashSet<Block> matched)
    {
        StartCoroutine(DestroyBlockCorutine(matched));
    }
    public bool CheckDropBlock()
    {
        Block[] blocks = FindObjectsByType<Block>(FindObjectsSortMode.None);
        HashSet<int> occupied = new HashSet<int>();
        Dictionary<Block, int> blockIndex = new Dictionary<Block, int>();

        //보드에 있는 블럭과 앵커를 인덱스로 연결
        foreach (Block block in blocks)
        {
            if (!block) continue;
            var rt = block.GetRectTransform;
            int idx = GetClosestAnchorIndex(rt.anchoredPosition);
            
            if(idx >= 0)
            {
                occupied.Add(idx);
                blockIndex[block] = idx;
            }
        }

        //보드에 있는 잭블럭과 앵커를 인덱스로 연결
        var jacks = GameObject.FindGameObjectsWithTag("Jack");
        foreach (var jack in jacks)
        {
            var rt = jack.GetComponent<RectTransform>();
            if (!rt) continue;
            int idx = GetClosestAnchorIndex(rt.anchoredPosition);
            if (idx >= 0) occupied.Add(idx);
        }

        var moves = new List<(Block block, int from, int to)>();
        foreach( var item in blockIndex)
        {
            int curr = item.Value;
            int to = curr;
            int south;
            while (GetSouthNeighbor(to, out south) && !occupied.Contains(south))
                to = south;

            if(to != curr)
            {
                occupied.Remove(curr);
                occupied.Add(to);
                moves.Add((item.Key,curr,to));
            }
        }

        foreach(var m in moves)
        {
            var rt = m.block.GetRectTransform;
            StartCoroutine(DropBlock(rt, m.to, 0.15f));
        }

        return moves.Count > 0;
    }

    private void InitializeBoard(string[][] boardMap)
    {
        int rCnt = boardMap.Length;

        boardStart = new int[rCnt];

        CalculateNeighborDist();

        //앵커위치를 컨테이너 기준 좌표계로 변환
        anchorsLocalContainer = new List<Vector2>(anchors.Count);

        foreach(var anchor in anchors)
        {
            anchorsLocalContainer.Add(ToContainerLocal(anchor));
        }

        southStepLocal = ToContainerLocal(neighborAnchorB) - ToContainerLocal(neighborAnchorA);

        int startidx = 0;
        for(int i =0; i< rCnt; ++i)
        {
            boardStart[i] = startidx;
            startidx += boardMap[i].Length;
        }

        for (int i = 0; i<rCnt; ++i)
        {
            var line = boardMap[i];
            {
                for(int j =0; j<line.Length; ++j)
                {
                    string token = line[j];
                    if (string.IsNullOrEmpty(token) || token == ".") continue;

                    GameObject prefab = blockPrefab;
                    if(token == "jack")
                        prefab = jackBlockPrefab;

                    Vector2 localPos = GetBoardLocalPos(i,j);
                    GameObject go = Instantiate(prefab, blockContainer);

                    var rt = go.GetComponent<RectTransform>();
                    if(rt) rt.anchoredPosition = localPos;
                    var block = go.GetComponent<Block>();
                    if (block) block.SetBlockTexture(token);
                }
            }
        }
    }

    private int GetClosestAnchorIndex(Vector2 anchoredPosition)
    {
        int index = -1;
        float distance = float.MaxValue;

        for(int i =0; i< anchorsLocalContainer.Count; ++i)
        {
            float d = (anchorsLocalContainer[i] - anchoredPosition).sqrMagnitude;
            if(d < distance)
            {
                distance = d; 
                index = i;
            }
        }

        return (distance <= AnchorSnapEps * AnchorSnapEps) ? index:-1;
    }

    private bool GetSouthNeighbor(int index, out int southIndex)
    {
        southIndex = -1;
        if (index < 0 || index >= anchorsLocalContainer.Count) return false;

        Vector2 candidate = anchorsLocalContainer[index] + southStepLocal;

        int near = GetClosestAnchorIndex(candidate);
        if(near >= 0)
        {
            Vector2 delta = anchorsLocalContainer[near] - anchorsLocalContainer[index];
            if(Vector2.Dot(delta.normalized,southStepLocal.normalized) > 0.95f)
            {
                southIndex = near;
                return true;
            }
        }
        return false;
    }
    private void CalculateNeighborDist()
    {

        Vector2 pa = neighborAnchorA.anchoredPosition;
        Vector2 pb = neighborAnchorB.anchoredPosition;

        NeigborDist = Vector2.Distance(pa, pb);
    }

    private int LinearIndex(int i, int j)
    {
        if (i < 0 || i >= boardStart.Length) throw new System.IndexOutOfRangeException($"col {i}");
        int start = boardStart[i];
        int next = (i + 1 < boardStart.Length) ? boardStart[i + 1] : anchors.Count;
        int len = next - start;
        if (j < 0 || j >= len) throw new System.IndexOutOfRangeException($"col {j} in row {i} (len {len})");
        return start + j;
    }
    private Vector2 GetBoardLocalPos(int i, int j)
    {
        RectTransform rt = anchors[LinearIndex(i,j)];

        Vector3 world = rt.TransformPoint(rt.rect.center);
        Vector2 local;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            blockContainer,
            RectTransformUtility.WorldToScreenPoint(null, world),
            null,
            out local);

        return local;
    }

    private Vector2 ToContainerLocal(RectTransform rt)
    {
        Vector3 world = rt.TransformPoint(rt.rect.center);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
        blockContainer,
        RectTransformUtility.WorldToScreenPoint(null, world),
        null,
        out var local);
        return local;
    }

    private IEnumerator RepeatDropBlock(float duration = 0.15f)
    {
        const int MaxPass = 16;
        int pass = 0;

        while (pass++ < MaxPass)
        {
            bool moved = CheckDropBlock();
            if (!moved) break;                  // 더 이상 내려갈 게 없으면 종료
            if (duration > 0f)
                yield return new WaitForSeconds(duration);
            else
                yield return null;
        }
    }
    private IEnumerator DestroyBlockCorutine(HashSet<Block> matched)
    {

        var list = new List<Block>(matched);
        IncreamentScore(list.Count);
        foreach (var block in list)
        {
            if (block)
                Destroy(block.gameObject);

        }

        yield return null;

        yield return StartCoroutine(RepeatDropBlock());
    }
    private IEnumerator DropBlock(RectTransform rt,int to, float duration)
    {
        Vector2 start = rt.anchoredPosition;
        Vector2 target = anchorsLocalContainer[to];

        float t = 0f;
        if(duration <= 0f) { rt.anchoredPosition = target; yield break; }

        while(t < 1f)
        {
            t += Mathf.Clamp01(Time.deltaTime / duration);
            rt.anchoredPosition = Vector2.Lerp(start, target, t);
            yield return null;
        }

        rt.anchoredPosition = target;
    }
}
