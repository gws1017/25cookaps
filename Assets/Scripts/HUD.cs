using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class HUD : MonoBehaviour
{
    [SerializeField] Text scoreText;
    [SerializeField] TMP_Text jackGoalText;
    [SerializeField] GameObject clearUIObject;

    // Update is called once per frame
    void Update()
    {
        if(jackGoalText != null)
        {
            jackGoalText.SetText("{0}", BoardManager.Instance.JackRemain);
        }
        if(scoreText != null)
        {
            scoreText.text = BoardManager.Instance.Score.ToString();
        }
    }

    public void ShowClearUI()
    {
        clearUIObject.SetActive(true);
    }
}
