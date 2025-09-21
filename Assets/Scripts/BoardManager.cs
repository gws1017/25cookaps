using NUnit.Framework;
using System.Collections.Generic;
using UnityEngine.UI;
using UnityEngine;
using Newtonsoft.Json;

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
    [SerializeField] private GameObject blockPrefab;
    [SerializeField] private GameObject jackBlockPrefab;

    [SerializeField] private RectTransform blockContainer;

    [SerializeField] private List<RectTransform> anchors;

    [SerializeField] private float xOffset = 20f;
    [SerializeField] private float yOffset = 8f;

    private int[] boardStart;
    private BoardData mapData;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        TextAsset mapJson = Resources.Load<TextAsset>("Json/boardMap");
        mapData = JsonConvert.DeserializeObject<BoardData>(mapJson.text);

        InitializeBoard(mapData.root[0].board);
    }

    void InitializeBoard(string[][] boardMap)
    {
        int rCnt = boardMap.Length;

        boardStart = new int[rCnt];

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
    int LinearIndex(int i, int j)
    {
        if (i < 0 || i >= boardStart.Length) throw new System.IndexOutOfRangeException($"col {i}");
        int start = boardStart[i];
        int next = (i + 1 < boardStart.Length) ? boardStart[i + 1] : anchors.Count;
        int len = next - start;
        if (j < 0 || j >= len) throw new System.IndexOutOfRangeException($"col {j} in row {i} (len {len})");
        return start + j;
    }
    Vector2 GetBoardLocalPos(int i, int j)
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

    void SetBlockTexture(GameObject go, string token)
    {
        var image = go.GetComponent<Image>();

        if (!image) return;

        switch(token)
        {
            case "g": image.sprite = Resources.Load<Sprite>("Textures/Block_g"); break;
            case "b": image.sprite = Resources.Load<Sprite>("Textures/Block_o"); break; //파란색 텍스처없어서 오렌지로 대체함
            case "r": image.sprite = Resources.Load<Sprite>("Textures/Block_r"); break;
            case "y": image.sprite = Resources.Load<Sprite>("Textures/Block_y"); break;
            case "pp": image.sprite = Resources.Load<Sprite>("Textures/Block_pp"); break;
            case "p": image.sprite = Resources.Load<Sprite>("Textures/Block_p"); break;
        }
    }
}
