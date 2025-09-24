using NUnit.Framework;
using System.Collections.Generic;
using UnityEngine.UI;
using UnityEngine;
using Newtonsoft.Json;
using static UnityEngine.GraphicsBuffer;
using UnityEngine.LightTransport;
using System.Collections;
using UnityEngine.InputSystem.HID;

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
    public const int JACK_SCORE = 300;

    [SerializeField] private HUD hud;
    [Header("Prefab")]
    [SerializeField] private GameObject blockPrefab;
    [SerializeField] private GameObject jackBlockPrefab;

    [Header("RectTransform")]
    [SerializeField] private RectTransform blockContainer;

    [SerializeField] private List<RectTransform> anchors;
    [SerializeField] private List<Vector2> anchorsLocalContainer;
    [SerializeField] private RectTransform neighborAnchorA;
    [SerializeField] private RectTransform neighborAnchorB;

    [Header("Create")]
    [SerializeField] private List<RectTransform> createBlockLines;
    private int[] createAnchorIndices;
    private string[][] pool;
    private int[] poolRowPtr;

    [Header("Game Info")]
    [SerializeField] private int score = 0;
    [SerializeField] private int jackGoal = 10;     // 인스펙터에서 목표 개수 세팅
    [SerializeField] private int jackRemain = 0;
    [SerializeField] private int comboCount = 0;
    public int JackRemain => jackRemain;
    public int JackGoal => jackGoal;
    public int Score => score;

    private int[] boardStart;
    private BoardData mapData;
    private Vector2 southStepLocal;
    private const float AnchorSnapEps = 0.5f;

    private bool isCascading = false;
    private bool spawnedThisCycle = false;

    public void IncreamentScore(int cnt) { score += cnt * BASIC_SCORE * Mathf.Max(1,comboCount-1); }
    public void IncreamentJackScore(int cnt) { score += cnt * JACK_SCORE; }

    private void Awake()
    {
        SingleTon();
    }
    void Start()
    {
        TextAsset mapJson = Resources.Load<TextAsset>("Json/boardMap");
        mapData = JsonConvert.DeserializeObject<BoardData>(mapJson.text);

        pool = mapData.root[0].pool;

        jackRemain = jackGoal;

        InitializeBoard(mapData.root[0].board);
    }
    public void DestroyBlock(HashSet<Block> matched)
    {
        StartCoroutine(CascadeUntilStableThenRefill(matched));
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

    #region Private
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

        InitializeCreateAnchor();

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

    private void InitializeCreateAnchor()
    {
        if (createBlockLines == null) return;

        createAnchorIndices = new int[createBlockLines.Count];

        for (int i = 0; i < createBlockLines.Count; ++i)
        {
            int idx = GetClosestAnchorIndex(ToContainerLocal(createBlockLines[i]));
            createAnchorIndices[i] = idx;
        }

        int colCount = createAnchorIndices != null ? createAnchorIndices.Length : 0;
        poolRowPtr = new int[colCount];
        for (int c = 0; c < colCount; ++c) poolRowPtr[c] = 0;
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

    private HashSet<Block> FindAnyMatchesOnBoard()
    {
        var all = new HashSet<Block>();
        var blocks = FindObjectsByType<Block>(FindObjectsSortMode.None);

        foreach (var block in blocks)
        {
            if (!block) continue;
            var lines = block.CollectMatchesAroundSelf();
            foreach (var line in lines)
                foreach (var x in line)
                    all.Add(x);
        }
        return all.Count > 0 ? all : null;
    }

    private string PullNextTokenForColumn(int col)
    {
        if (pool == null || pool.Length == 0) return null;
        if (poolRowPtr == null) return null;
        if (col < 0 || col >= poolRowPtr.Length) return null;

        int r = poolRowPtr[col];
        while (r < pool.Length)
        {
            var row = pool[r];
            
            if (row != null && col < row.Length)
            {
                string tok = row[col];
                if (!string.IsNullOrEmpty(tok) && tok != ".")
                {
                    row[col] = ".";       // 소비 마킹
                    poolRowPtr[col] = r;  // 현재 행을 가리킨 상태 유지
                    return tok;
                }
            }
            r++; // 이 열에서는 다음 행을 보자
            poolRowPtr[col] = r;
        }
        return null; // 이 열은 더 이상 공급할 블록이 없음
    }

    private bool SpawnOnceByColumns()
    {
        if (createAnchorIndices == null || createAnchorIndices.Length == 0) return false;

        bool spawnedAny = false;
        int colCount = createAnchorIndices.Length;

        for (int c = 0; c < colCount; ++c)
        {
            int anchorIndex = createAnchorIndices[c];
            if (anchorIndex < 0) continue;

            if (IsAnchorOccupied(anchorIndex)) continue; // 꽉 차있으면 패스

            string tok = PullNextTokenForColumn(c);
            if (string.IsNullOrEmpty(tok)) continue;     // 이 열에 공급할 게 없음

            // 스폰
            GameObject prefab = (tok == "jack") ? jackBlockPrefab : blockPrefab;
            GameObject go = Instantiate(prefab, blockContainer);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = anchorsLocalContainer[anchorIndex];

            var block = go.GetComponent<Block>();
            if (block) block.SetBlockTexture(tok);

            spawnedAny = true;
        }

        return spawnedAny;
    }

    private bool IsAnchorOccupied(int anchorIndex)
    {
        if (anchorIndex < 0) return true;

        // 블럭들
        foreach (var block in FindObjectsByType<Block>(FindObjectsSortMode.None))
        {
            if (!block) continue;
            int idx = GetClosestAnchorIndex(block.GetRectTransform.anchoredPosition);
            if (idx == anchorIndex) return true;
        }
        // 잭블럭들
        foreach (var jack in GameObject.FindGameObjectsWithTag("Jack"))
        {
            var rt = jack.GetComponent<RectTransform>();
            if (!rt) continue;
            int idx = GetClosestAnchorIndex(rt.anchoredPosition);
            if (idx == anchorIndex) return true;
        }
        return false;
    }
    private void CalculateNeighborDist()
    {

        Vector3 wa = neighborAnchorA.TransformPoint(neighborAnchorA.rect.center);
        Vector3 wb = neighborAnchorB.TransformPoint(neighborAnchorB.rect.center);

        NeigborDist = Vector2.Distance(wa, wb);
    }

    private void OnJackCollected(int add = 1)
    {
        if (jackRemain >= 1)
        {
            jackRemain -= add;
            IncreamentJackScore(add);
            
        }
        if (jackRemain <= 0)
        {
            hud.ShowClearUI();
            Debug.Log($"[Jack] All collected! ({jackRemain}/{jackGoal}) – Level Clear!");
        }
        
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

        var jackSet = new HashSet<GameObject>();
        foreach (var block in list)
        {
            if (!block) continue;
            var around = block.FindAdjacentJacks();
            foreach (var j in around)
                if (j) jackSet.Add(j);
        }

        if (jackSet.Count > 0)
        {
            //Jack Animation
            OnJackCollected(jackSet.Count);
        }


        foreach (var block in list)
        {
            if (block)
                Destroy(block.gameObject);
        }
        IncreamentScore(list.Count);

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

    private IEnumerator RefillFromPoolUntilBlocked(float dropDuration = 0.15f)
    {
        bool anySpawned = false;
        while (true)
        {
            bool spawned = SpawnOnceByColumns(); // 이번 패스에 1개 이상 생성?
            anySpawned |= spawned;               // 누적

            if (!spawned) break;

            yield return null;
            yield return StartCoroutine(RepeatDropBlock(dropDuration));
        }
        spawnedThisCycle = anySpawned;
    }

    private IEnumerator StabilizeWithoutSpawn(HashSet<Block> seed = null)
    {
        while (true)
        {
            //드랍
            yield return StartCoroutine(RepeatDropBlock());

            //매치 검사
            var matches = (seed != null && seed.Count > 0) ? seed : FindAnyMatchesOnBoard();
            seed = null;

            if (matches != null && matches.Count > 0)
            {
                comboCount++;
                //파괴
                yield return StartCoroutine(DestroyBlockCorutine(matches));
                // 파괴하면 다시 루프 처음으로 돌아가 드랍 → 매치 검사 반복
                continue;
            }

            yield break;
        }
    }

    private IEnumerator CascadeUntilStableThenRefill(HashSet<Block> seed)
    {
        if (isCascading) yield break;
        isCascading = true;

        comboCount = 0;
        while (true)
        {
            //드랍↔연쇄파괴
            yield return StartCoroutine(StabilizeWithoutSpawn(seed));
            seed = null;
            yield return null;
            //리필
            spawnedThisCycle = false;
            yield return StartCoroutine(RefillFromPoolUntilBlocked());
            yield return null;

            //추가 생성된 블럭 파괴 체크
            yield return StartCoroutine(StabilizeWithoutSpawn(seed));
            yield return null;

            // 이번 사이클에 아무것도 못 채웠으면 종료
            if (!spawnedThisCycle) break;
        }

        comboCount = 0;
        isCascading = false;
    }
    [ContextMenu("Refill From Pool (Try)")]
    private void DebugRefillFromPool()
    {
        StartCoroutine(RefillFromPoolUntilBlocked());
    }

    #endregion
}
