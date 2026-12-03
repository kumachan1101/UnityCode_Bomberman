using UnityEngine;

public class GameStartCanvas : MonoBehaviour
{
    public void LoadGameScene()
    {
        GameManager cGameManager = GameObject.Find("GameManager").GetComponent<GameManager>();
        ResponsiveTitleUiController title = GetComponent<ResponsiveTitleUiController>();
        cGameManager.StartLocalStage(title != null ? title.SelectedLocalStage : 1);
    }
    public void LoadGameOnline()
    {
        GameManager cGameManager = GameObject.Find("GameManager").GetComponent<GameManager>();
        cGameManager.SwitchGameOnline();
    }
    public void LoadGameTower()
    {
        GameManager cGameManager = GameObject.Find("GameManager").GetComponent<GameManager>();
        cGameManager.SwitchTowerScene();
    }
    public void LoadGameTowerOnline()
    {
        GameManager cGameManager = GameObject.Find("GameManager").GetComponent<GameManager>();
        cGameManager.SwitchGameTowerOnline();
    }

}
