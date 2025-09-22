using NUnit.Framework;
using System.Collections.Generic;
using UnityEngine.UI;
using UnityEngine;
using Newtonsoft.Json;
using static UnityEngine.GraphicsBuffer;
using UnityEngine.LightTransport;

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
    [SerializeField] private RectTransform neighborAnchorA;
    [SerializeField] private RectTransform neighborAnchorB;

    [Header("Game Info")]
    [SerializeField] private int score = 0;
    public int Score => score;

    private int[] boardStart;
    private BoardData mapData;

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

    private void InitializeBoard(string[][] boardMap)
    {
        int rCnt = boardMap.Length;

        boardStart = new int[rCnt];

        CalculateNeighborDist();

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

}
