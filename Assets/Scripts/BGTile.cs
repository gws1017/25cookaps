using UnityEngine;

public class BGTile : MonoBehaviour
{
    [SerializeField] private float scaleFactor;
    [SerializeField] private float aspect;

    void Start()
    {
        aspect = (float)Screen.width / (float)Screen.height;
        transform.localScale = Vector3.one * aspect * scaleFactor;
    }

}
