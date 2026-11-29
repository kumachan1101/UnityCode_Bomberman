using UnityEngine;
using Photon.Pun;
using UnityEngine.UI;
public class PowerGage_Slider : MonoBehaviourPunCallbacks, IPunInstantiateMagicCallback
{
	protected Slider cSlider;
	private Text powerReadout;
	private int iPlayerCnt;
	private int iPlayerNo;
	private int iPlayerNo_before;

    public void OnPhotonInstantiate(PhotonMessageInfo info)
    {
        object[] data = info.photonView.InstantiationData;
        iPlayerCnt = (int)data[0];
        iPlayerNo = (int)data[1];
    }

	public void SetPlayerCnt(int iCnt){
		//iPlayerNo_before = iPlayerCnt;
		iPlayerCnt = iCnt;
	}
	public void SetPlayerNo(int iNo){
		iPlayerNo = iNo;
		RefreshReadout();
	}
	public int GetPlayerNo(){
		return iPlayerNo;
	}
	public int GetPlayerPosition(){
		return iPlayerCnt;
	}


	void Awake(){
	}
	void Start(){
		init();
	}
	void Update() {
		RefreshReadout();
		if(iPlayerNo_before == iPlayerCnt){
			return;
		}
		iPlayerNo_before = iPlayerCnt;
		SetSliderPos(iPlayerCnt);
	}
	private void init()
	{
		cSlider = transform.Find("Slider").GetComponent<Slider>();
		SetSliderPos(iPlayerCnt); //プレイヤーの位置設定では、現在のプレイヤー人数の合計値を設定

		Color cColor = GetColor(iPlayerNo);
		SetSliderColor(cColor);
		EnsureReadout();
		RefreshReadout();
	}

	public bool HasPowerReadout => powerReadout != null;
	public string PowerReadoutText => powerReadout != null ? powerReadout.text : string.Empty;

	public void RefreshReadout()
	{
		if (cSlider == null)
		{
			Transform sliderTransform = transform.Find("Slider");
			if (sliderTransform == null) return;
			cSlider = sliderTransform.GetComponent<Slider>();
		}
		EnsureReadout();
		if (powerReadout == null) return;
		string prefix = this is PowerGage_Slider_Tower ? "T" : "P";
		int current = Mathf.Max(0, Mathf.CeilToInt(cSlider.value));
		int maximum = Mathf.Max(1, Mathf.CeilToInt(cSlider.maxValue));
		powerReadout.text = prefix + Mathf.Max(1, iPlayerNo) +
			"  POWER  " + current + " / " + maximum;
	}

	public virtual void SetSliderPos(int iPlayerPos){
		iPlayerCnt = iPlayerPos;
		ResponsiveGameUiController.LayoutPowerGauge(this);
	}

	private void SetSliderColor(Color sliderColor){
        // スライダーの色を変更
        Image fillImage = cSlider.fillRect.GetComponent<Image>(); // Fill部分のImageコンポーネントを取得します。
        if (fillImage != null)
        {
            fillImage.color = sliderColor; // Fill部分の色を設定します。
        }

        // 必要に応じてBackgroundの色も変更
		Transform backgroundTransform = cSlider.transform.Find("Background");
		Image backgroundImage = backgroundTransform != null
			? backgroundTransform.GetComponent<Image>() : null;
        if (backgroundImage != null)
        {
            backgroundImage.color = new Color(0.025f, 0.035f, 0.055f, 0.96f);
        }
	}

	private void EnsureReadout()
	{
		if (powerReadout != null || cSlider == null) return;
		Transform existing = cSlider.transform.Find("PowerReadout");
		if (existing != null) powerReadout = existing.GetComponent<Text>();
		if (powerReadout != null) return;

		GameObject labelObject = new GameObject("PowerReadout",
			typeof(RectTransform), typeof(CanvasRenderer), typeof(Text), typeof(Outline));
		labelObject.transform.SetParent(cSlider.transform, false);
		RectTransform rect = labelObject.GetComponent<RectTransform>();
		rect.anchorMin = Vector2.zero;
		rect.anchorMax = Vector2.one;
		rect.offsetMin = new Vector2(6f, 1f);
		rect.offsetMax = new Vector2(-6f, -1f);
		powerReadout = labelObject.GetComponent<Text>();
		powerReadout.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
		powerReadout.fontStyle = FontStyle.Bold;
		powerReadout.fontSize = 20;
		powerReadout.alignment = TextAnchor.MiddleCenter;
		powerReadout.color = Color.white;
		powerReadout.raycastTarget = false;
		powerReadout.resizeTextForBestFit = true;
		powerReadout.resizeTextMinSize = 13;
		powerReadout.resizeTextMaxSize = 22;
		Outline outline = labelObject.GetComponent<Outline>();
		outline.effectColor = new Color(0f, 0f, 0f, 0.96f);
		outline.effectDistance = new Vector2(1.6f, -1.6f);
	}

	private Color GetColor(int value)
	{
		switch (value)
		{
			case 1:
				return new Color(0.98f, 0.08f, 0.2f, 1f); // 赤
			case 2:
				return new Color(0.08f, 0.38f, 1f, 1f); // 青
			case 3:
				return new Color(0.08f, 0.92f, 0.2f, 1f); // 緑
			case 4:
				return new Color(1f, 0.86f, 0.04f, 1f); // 黄色
			default:
				return Color.white; // デフォルト値（白）
		}
	}

}

