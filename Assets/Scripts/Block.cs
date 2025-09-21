using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class Block : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler
{
    [SerializeField] private Block[] neighbors = new Block[6];
    public string blockType;

    void Start()
    {
        
    }


    void Update()
    {
        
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
        throw new System.NotImplementedException();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        throw new System.NotImplementedException();
    }

    public void OnDrag(PointerEventData eventData)
    {
        throw new System.NotImplementedException();
    }
}
