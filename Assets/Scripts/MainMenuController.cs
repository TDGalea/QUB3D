using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenuController : MonoBehaviour {

	public GameObject mainMenuBtns, settingsPanel, highscorePanel,colorIncBtn,colorDecBtn,speedIncBtn,speedDecBtn,backGroundMusicController;
	public Text currentColorsValue, currentSpeedValue, cameraView, soundEnabled, vibrationEnabled, bkMusicEnabled;
	public Text[] highScoreTxt=new Text[7];

	private bool inSettings=false,inHighscore=false;
	GameObject modePanel;                 // Play -> Arcade / Practice (+ practice colours & speed), built in code
	ControlsPage controlsPage;            // Settings -> Controls (key binding), built in code
	Text arcadeTab, practiceTab, globalTab;   // highscore panel tabs, built in code
	Text boardStatus;                     // over the global board: loading, offline, empty
	enum Board { Arcade, Practice, Global }
	Board board = Board.Arcade;

	AudioSource aud,bkAud;
	GameController gameControllerScript; 

	void Awake(){
		GameAudio.TakeOverSceneMusic (backGroundMusicController.GetComponent<AudioSource> ());
	}

	void Start(){
		gameControllerScript = GameObject.FindGameObjectWithTag ("GameDataController").GetComponent<GameController> ();
		aud = GetComponent<AudioSource> ();
		bkAud = backGroundMusicController.GetComponent<AudioSource> ();
		cameraView.text=PlayerPrefs.GetInt ("CameraType").ToString()+"D";
		if(PlayerPrefs.GetInt ("SoundEnabled")==1){
			soundEnabled.text="ON";
		}
		else{
			soundEnabled.text="OFF";
		}
		if(PlayerPrefs.GetInt ("BkMusicEnabled")==1){
			bkMusicEnabled.text="ON";
			GameAudio.PlayMenuMusic ();
		}
		else{
			bkMusicEnabled.text="OFF";
			GameAudio.StopMusic ();
		}
		if(PlayerPrefs.GetInt ("VibrationEnabled")==1){
			vibrationEnabled.text="ON";
		}
		else{
			vibrationEnabled.text="OFF";
		}
		Leaderboard.ClearOldTables ();
		GlobalScores.Flush ();                 // scores from games finished offline
		BuildModePanel ();
		BuildControls ();
		BuildHighscoreRows ();
		BuildHighscoreTabs ();
		BuildVolumeSliders ();
		SkinMenu ();
		MatchRowLabels (modePanel);
		MatchRowLabels (settingsPanel);
		RefreshPracticeFields ();
		HighScoreDisplay ();
	}

	// The fly-through camera's 100° field of view is vertical. On a wide screen that opens up to ~130°
	// across and looks out past the tunnel walls, so there it is held at 100° across instead: the same
	// tunnel view as portrait, turned on its side.
	const float TunnelFov = 100f;
	Camera tunnelCam;
	void LateUpdate(){
		if (tunnelCam == null) tunnelCam = Camera.main;
		if (tunnelCam == null) return;
		float aspect = (float)Screen.width / Screen.height;
		tunnelCam.fieldOfView = aspect > 1f ? Camera.HorizontalToVerticalFieldOfView (TunnelFov, aspect) : TunnelFov;
	}

	void Update(){
		if (settingsPanel.activeInHierarchy) ShowVibrationRow ();
		if (Controls.MenuBackPressed ()) {
			if (UiKit.Asking) {
				UiKit.CancelAsk ();                             // e.g. "Continue previous game?": back to the mode page
			} else if (controlsPage != null && controlsPage.gameObject.activeSelf) {
				if (!controlsPage.Listening) CloseControls ();     // (while listening, Back cancels that instead)
			} else if (inSettings || inHighscore) {
				MainMenuBtn ();
				inSettings = false;
				inHighscore = false;
			} else if (CanQuit) {
				Exit ();
			}
		}
	}

	public void StartArcade () { StartMode (false); }
	public void StartPractice () { StartMode (true); }

	// A saved game for this mode? Offer to continue it, or throw it away and start fresh.
	void StartMode (bool practice) {
		GameMode.Practice = practice;
		Game.ResumeRequested = false;
		if (!Game.HasSave (practice)) { NewGame (); return; }
		GameAudio.Click ();
		UiKit.Ask (mainMenuBtns.GetComponentInParent<Canvas> ().rootCanvas, MenuFont, "CONTINUE PREVIOUS GAME?",
			() => { Game.ResumeRequested = true; NewGame (); },
			() => { Game.DeleteSave (practice); NewGame (); });
	}

	Font MenuFont { get { return mainMenuBtns.transform.Find ("Game Name Text").GetComponent<Text> ().font; } }

	public void OpenModePanel () {
		GameAudio.Click ();
		mainMenuBtns.SetActive (false);
		modePanel.SetActive (true);
		inSettings = true;                 // so Back / Escape returns to the main buttons
	}

	public void NewGame(){
		if (PlayerPrefs.GetInt ("SoundEnabled") == 1) {
			GameAudio.Click ();
		}
		if (modePanel != null) modePanel.SetActive (false);
		GameAudio.PlayGameplayMusic ();          // crossfade starts during the scene fade
		settingsPanel.SetActive (false);
		highscorePanel.SetActive (false);
		mainMenuBtns.SetActive (false);
		SimpleSceneFader.ChangeSceneWithFade("Game_Scene");
	}

	public void HighScore(){
		if (PlayerPrefs.GetInt ("SoundEnabled") == 1) {
			GameAudio.Click ();
		}
		mainMenuBtns.SetActive (false);
		highscorePanel.SetActive (true);
		inHighscore = true;
	}

	public void Settings(){
	    // change game player pref and then call a function to assign re-game variables according to new value player pref
		if (PlayerPrefs.GetInt ("SoundEnabled") == 1) {
			GameAudio.Click ();
		}
		mainMenuBtns.SetActive(false);
		settingsPanel.SetActive (true);
		inSettings = true;
	}

	// A web page can't close itself: there the Exit button goes and Back does nothing on the main menu.
#if UNITY_WEBGL && !UNITY_EDITOR
	const bool CanQuit = false;
#else
	const bool CanQuit = true;
#endif

	// Game over sound, fade to black (music fades with it), a moment's silence, then quit.
	public void Exit(){
		if (exiting) return;
		exiting = true;
		StartCoroutine (ExitSequence ());
	}

	bool exiting;
	const float ExitPause = 0.25f;

	IEnumerator ExitSequence () {
		Canvas canvas = mainMenuBtns.GetComponentInParent<Canvas> ().rootCanvas;
		RectTransform black = UiKit.Overlay (canvas, "Exit Fade", 0f);       // also blocks further taps
		Image img = black.GetComponent<Image> ();
		AudioClip end = GameAudio.Bank.gameEnd;
		bool sound = PlayerPrefs.GetInt ("SoundEnabled") == 1 && end != null;
		float fade = sound ? end.length : 1f;
		if (sound) GameAudio.GameEnd ();
		GameAudio.FadeOutMusic (fade);
		for (float t = 0; t < fade; t += Time.unscaledDeltaTime) {
			img.color = new Color (0, 0, 0, t / fade);
			yield return null;
		}
		img.color = Color.black;
		yield return new WaitForSecondsRealtime (ExitPause);
		Application.Quit ();
	}

	public void MainMenuBtn(){
		if (PlayerPrefs.GetInt ("SoundEnabled") == 1) {
			GameAudio.Click ();
		}
		settingsPanel.SetActive (false);
		if (modePanel != null) modePanel.SetActive (false);
		inSettings = false;
		highscorePanel.SetActive (false);
		inHighscore = false;
		mainMenuBtns.SetActive (true);
	}

	public void ColourValueChangeBtn(int dir){           // -1: fewer colours ;; +1: more (practice mode)
		GameAudio.Click ();
		GameMode.PracticeColours = GameMode.PracticeColours + (dir > 0 ? 1 : -1);
		RefreshPracticeFields ();
	}

	public void SpeedValueChangeBtn(int dir){            // -1: slower ;; +1: faster (practice mode)
		GameAudio.Click ();
		GameMode.PracticeSpeed = GameMode.PracticeSpeed + (dir > 0 ? 1 : -1);
		RefreshPracticeFields ();
	}

	void RefreshPracticeFields () {
		int c = GameMode.PracticeColours, sp = GameMode.PracticeSpeed;
		currentColorsValue.text = c.ToString ();
		currentSpeedValue.text = sp.ToString ();
		colorIncBtn.SetActive (c < GameMode.MaxColours);
		colorDecBtn.SetActive (c > GameMode.MinColours);
		speedIncBtn.SetActive (sp < GameMode.MaxSpeed);
		speedDecBtn.SetActive (sp > GameMode.MinSpeed);
	}

	public void CameraViewChangerBtn(){
		if (PlayerPrefs.GetInt ("SoundEnabled") == 1) {
			GameAudio.Click ();
		}
		if (PlayerPrefs.GetInt ("CameraType") == 3) {
			PlayerPrefs.SetInt ("CameraType", 2);
		} 
		else {
			PlayerPrefs.SetInt ("CameraType", 3);
		}
		cameraView.text=PlayerPrefs.GetInt ("CameraType").ToString()+"D";
		gameControllerScript.cameraType = PlayerPrefs.GetInt ("CameraType");
	}

	public void BkMusicEnablerBtn(){
		if (PlayerPrefs.GetInt ("SoundEnabled") == 1) {
			GameAudio.Click ();
		}
		if (PlayerPrefs.GetInt ("BkMusicEnabled") == 1) {
			PlayerPrefs.SetInt ("BkMusicEnabled", 0);
			GameAudio.SetMusicEnabled (false);
		} 
		else {
			PlayerPrefs.SetInt ("BkMusicEnabled", 1);
			GameAudio.SetMusicEnabled (true);
		}
		if(PlayerPrefs.GetInt ("BkMusicEnabled")==1){
			bkMusicEnabled.text="ON";
		}
		else{
			bkMusicEnabled.text="OFF";
		}
	}


	public void SoundEnablerBtn(){
		if (PlayerPrefs.GetInt ("SoundEnabled") == 1) {
			GameAudio.Click ();
		}
		if ((PlayerPrefs.GetInt ("SoundEnabled") == 1) ){
			PlayerPrefs.SetInt ("SoundEnabled", 0);
		} 
		else {
			PlayerPrefs.SetInt ("SoundEnabled", 1);
		}
		
		if(PlayerPrefs.GetInt ("SoundEnabled")==1){
			soundEnabled.text="ON";
		}
		else{
			soundEnabled.text="OFF";
		}
	}

	public void VibrationEnablerBtn(){
		if (PlayerPrefs.GetInt ("SoundEnabled") == 1) {
			GameAudio.Click ();
		}
		if ((PlayerPrefs.GetInt ("VibrationEnabled") == 1) ){
			PlayerPrefs.SetInt ("VibrationEnabled", 0);
		} 
		else {
			PlayerPrefs.SetInt ("VibrationEnabled", 1);
			Haptics.Confirm ();
		}

		if(PlayerPrefs.GetInt ("VibrationEnabled")==1){
			vibrationEnabled.text="ON";
		}
		else{
			vibrationEnabled.text="OFF";
		}
	}

	void HighScoreDisplay(){
		if (board == Board.Global) {
			ShowGlobal ();
			GlobalScores.Fetch (() => { if (board == Board.Global) ShowGlobal (); });
		} else {
			bool practice = board == Board.Practice;
			for (int i = 1; i <= Leaderboard.Size; i++) {
				int sc = Leaderboard.Score (practice, i);
				SetRow (i - 1, sc > 0 ? Leaderboard.Name (practice, i) : "", sc > 0 ? sc.ToString () : "0",
				        sc > 0 ? Leaderboard.Detail (practice, i) : "");
			}
			if (boardStatus != null) boardStatus.text = "";
		}
		if (arcadeTab != null) {
			arcadeTab.color = board == Board.Arcade ? Color.white : TabOff;
			practiceTab.color = board == Board.Practice ? Color.white : TabOff;
			globalTab.color = board == Board.Global ? Color.white : TabOff;
		}
	}

	// The online board: each name's best arcade score. The last copy fetched shows while a new one
	// loads, or when there's no network.
	void ShowGlobal () {
		var list = GlobalScores.Entries ?? new System.Collections.Generic.List<GlobalScores.Entry> ();
		for (int i = 0; i < rows.Length; i++) {
			if (i < list.Count) SetRow (i, list [i].name, list [i].score.ToString (), "LV " + list [i].level);
			else SetRow (i, "", list.Count == 0 ? "" : "0", "");
		}
		string status = "";
		if (GlobalScores.Status == GlobalScores.State.Loading && list.Count == 0) status = "LOADING";
		else if (GlobalScores.Status == GlobalScores.State.Offline) status = list.Count == 0 ? "OFFLINE" : "OFFLINE: LAST SEEN";
		else if (list.Count == 0 && GlobalScores.Status == GlobalScores.State.Ready) status = "NO SCORES YET";
		boardStatus.text = status;
		// In the middle of an empty table, or just under a full one.
		RectTransform st = (RectTransform)boardStatus.transform;
		st.anchoredPosition = new Vector2 (0, list.Count == 0 ? RowY (4) : RowY (Leaderboard.Size - 1) - 32f);
	}

	void SetRow (int i, string name, string score, string detail) {
		rows [i].name.text = name;
		rows [i].score.text = score;
		rows [i].detail.text = detail;
	}

	// ---------------------------------------------------------------- UI built in code
	// (the scenes are still in Unity 5.4's binary format, so new UI is cloned from existing pieces)

	static readonly Color TabOff = new Color (1f, 1f, 1f, 0.35f);

	static Button.ButtonClickedEvent Rewire (Button b, UnityEngine.Events.UnityAction action) {
		b.onClick = new Button.ButtonClickedEvent ();     // drops the scene's persistent wiring
		b.onClick.AddListener (action);
		return b.onClick;
	}

	// Mode panel: a copy of the settings panel holding ARCADE and PRACTICE rows, plus the practice
	// COLOURS and SPEED pickers (moved here from settings). The Play button opens it.
	// After fitting, gives a panel's row headings (ARCADE, PRACTICE, COLOURS, SPEED...) one size:
	// the smallest any of them needed.
	static void MatchRowLabels (GameObject panel) {
		Transform content = panel.transform.Find ("Settings Scroll View/Viewport/Content");
		var labels = new List<Text> ();
		foreach (Text t in content.GetComponentsInChildren<Text> (true))
			if (t.GetComponentInParent<Button> (true) == null && t.name != "Field value Text" && !t.name.Contains ("Level"))
				labels.Add (t);
		if (labels.Count == 0) return;
		foreach (Text t in labels)
			if (t.resizeTextForBestFit) {          // best-fit size isn't fontSize: size it ourselves instead
				t.resizeTextForBestFit = false;
				t.fontSize = t.resizeTextMaxSize;
				UiSkin.FitWords (t);
			}
		int size = int.MaxValue;
		foreach (Text t in labels) size = Mathf.Min (size, t.fontSize);
		foreach (Text t in labels) t.fontSize = size;
	}

	// A CONTROLS row at the end of the settings list, opening the key binding page.
	void BuildControls () {
		Transform settingsContent = settingsPanel.transform.Find ("Settings Scroll View/Viewport/Content");
		Transform toggleRow = settingsContent.Find ("Field Panel (2)");
		controlsPage = ControlsPage.Build (settingsPanel, toggleRow, MenuFont, CloseControls);
		Transform row = MakeGoRow (toggleRow, settingsContent, "CONTROLS", -10000f, OpenControls);   // sorted last by BuildVolumeSliders
		foreach (Button b in row.GetComponentsInChildren<Button> (true)) {
			b.name = "Controls Button";
			Text t = b.GetComponentInChildren<Text> (true);
			if (t != null) t.text = "";
		}
	}

	void OpenControls () {
		GameAudio.Click ();
		settingsPanel.SetActive (false);
		controlsPage.gameObject.SetActive (true);
	}

	void CloseControls () {
		GameAudio.Click ();
		controlsPage.gameObject.SetActive (false);
		settingsPanel.SetActive (true);
	}

	void BuildModePanel () {
		Transform settingsContent = settingsPanel.transform.Find ("Settings Scroll View/Viewport/Content");
		Transform colourRow = settingsContent.Find ("Field Panel");
		Transform speedRow = settingsContent.Find ("Field Panel (1)");
		Transform toggleRow = settingsContent.Find ("Field Panel (2)");      // "MUSIC  [ON]" row, used as a template

		modePanel = Instantiate (settingsPanel, settingsPanel.transform.parent);
		modePanel.name = "Mode Panel";
		modePanel.SetActive (false);
		Transform modeContent = modePanel.transform.Find ("Settings Scroll View/Viewport/Content");
		for (int i = modeContent.childCount - 1; i >= 0; i--) DestroyImmediate (modeContent.GetChild (i).gameObject);
		Rewire (modePanel.transform.Find ("Back Button").GetComponent<Button> (), MainMenuBtn);
		Image header = modePanel.transform.Find ("Settings Image").GetComponent<Image> ();
		Image playIcon = mainMenuBtns.transform.Find ("Start Game Button/Image").GetComponent<Image> ();
		header.sprite = playIcon.sprite;
		header.color = playIcon.color;

		const float practiceGap = 55f;          // sets PRACTICE and its settings apart from ARCADE
		MakeGoRow (toggleRow, modeContent, "ARCADE", -15f, StartArcade);
		MakeGoRow (toggleRow, modeContent, "PRACTICE", -150f - practiceGap, StartPractice);
		MoveRow (colourRow, modeContent, -285f - practiceGap);
		MoveRow (speedRow, modeContent, -420f - practiceGap);
		SetHeight (modeContent, 570f + practiceGap);
		Rewire (colourRow.Find ("Increase Button").GetComponent<Button> (), () => ColourValueChangeBtn (1));
		Rewire (colourRow.Find ("Decrease Button").GetComponent<Button> (), () => ColourValueChangeBtn (-1));
		Rewire (speedRow.Find ("Increase Button").GetComponent<Button> (), () => SpeedValueChangeBtn (1));
		Rewire (speedRow.Find ("Decrease Button").GetComponent<Button> (), () => SpeedValueChangeBtn (-1));

		// Settings keeps the remaining rows, shifted up into the gap.
		foreach (Transform row in settingsContent) {
			RectTransform rt = (RectTransform)row;
			rt.anchoredPosition += new Vector2 (0, 270f);
		}
		SetHeight (settingsContent, 580f);

		Rewire (mainMenuBtns.transform.Find ("Start Game Button").GetComponent<Button> (), OpenModePanel);
	}

	Transform MakeGoRow (Transform template, Transform parent, string label, float y, UnityEngine.Events.UnityAction action) {
		Transform row = Instantiate (template.gameObject, parent).transform;
		row.name = label + " Row";
		((RectTransform)row).anchoredPosition = new Vector2 (((RectTransform)template).anchoredPosition.x, y);
		foreach (Transform child in row) {
			Button b = child.GetComponent<Button> ();
			if (b != null) {
				Rewire (b, action);
				Text t = child.GetComponentInChildren<Text> (true);
				if (t != null) t.text = "GO";
			} else {
				Text t = child.GetComponent<Text> ();
				if (t != null) {
					t.text = label;
					t.alignment = TextAnchor.MiddleCenter;          // centred on the row, like COLOURS / SPEED
					t.raycastTarget = false;                         // its box now overlaps GO: don't swallow the taps
					RectTransform lrt = (RectTransform)t.transform;
					lrt.anchoredPosition = new Vector2 (0, lrt.anchoredPosition.y);
					// keep clear of the GO button (and, by symmetry, the left edge), like COLOURS / SPEED
					lrt.anchorMin = new Vector2 (0.5f, lrt.anchorMin.y);
					lrt.anchorMax = new Vector2 (0.5f, lrt.anchorMax.y);
					lrt.sizeDelta = new Vector2 (((RectTransform)row).rect.width - 2 * 115f, lrt.sizeDelta.y);
				}
			}
		}
		return row;
	}

	static void MoveRow (Transform row, Transform parent, float y) {
		row.SetParent (parent, false);
		RectTransform rt = (RectTransform)row;
		rt.anchoredPosition = new Vector2 (rt.anchoredPosition.x, y);
	}

	static void SetHeight (Transform content, float h) {
		RectTransform rt = (RectTransform)content;
		rt.sizeDelta = new Vector2 (rt.sizeDelta.x, h);
	}

	// Icon style shared with the specials; the main buttons in one still column under a plain white title.
	void SkinMenu () {
		UiSkin.Apply (mainMenuBtns.transform.root);
		UiSkin.Header (settingsPanel.transform.Find ("Settings Image").GetComponent<Image> (), "settings");
		UiSkin.Header (modePanel.transform.Find ("Settings Image").GetComponent<Image> (), "play");
		Transform hs = highscorePanel.transform.Find ("Highscore Image");
		if (hs != null) UiSkin.Header (hs.GetComponent<Image> (), "leaderboard");

		foreach (GameObject panel in new[] { settingsPanel, modePanel, highscorePanel, controlsPage.gameObject }) {
			Transform back = panel.transform.Find ("Back Button");
			if (back != null) UiSkin.InsetLeft ((RectTransform)back, 14f);
		}

		string[] column = CanQuit ? new[] { "Start Game Button", "HighScore Button", "Settings Button", "Exit Button" }
		                          : new[] { "Start Game Button", "HighScore Button", "Settings Button" };
		if (!CanQuit) mainMenuBtns.transform.Find ("Exit Button").gameObject.SetActive (false);
		const float size = 110f, step = 135f;
		float top = CanQuit ? 120f : 120f - step / 2;   // three buttons centred where four were
		for (int i = 0; i < column.Length; i++) {
			RectTransform rt = (RectTransform)mainMenuBtns.transform.Find (column [i]);
			UiSkin.Still (rt.gameObject);
			rt.sizeDelta = new Vector2 (size, size);
			rt.anchoredPosition = new Vector2 (0, top - i * step);
		}
		Transform title = mainMenuBtns.transform.Find ("Game Name Text");
		UiSkin.Still (title.gameObject);
		Text titleText = title.GetComponent<Text> ();
		titleText.color = Color.white;
		titleText.text = "QUB3D";
	}

	// ARCADE / PRACTICE tabs under the highscore list, cloned from a list entry.
	void BuildHighscoreTabs () {
		Text template = highScoreTxt [highScoreTxt.Length - 1];
		arcadeTab = MakeTab (template, "ARCADE", -150f, Board.Arcade);
		practiceTab = MakeTab (template, "PRACTICE", 0f, Board.Practice);
		globalTab = MakeTab (template, "GLOBAL", 150f, Board.Global);
		boardStatus = UiKit.Label (highscorePanel.transform, "Board Status", "", template.font, 24,
		                           new Vector2 (0, RowY (Leaderboard.Size - 1) - 30f), new Vector2 (400, 36));
		boardStatus.color = new Color (1f, 1f, 1f, 0.6f);
		foreach (Text tab in new[] { arcadeTab, practiceTab, globalTab }) {
			RectTransform rt = (RectTransform)tab.transform;
			rt.anchoredPosition = new Vector2 (rt.anchoredPosition.x, RowY (Leaderboard.Size - 1) - 75f);
		}
	}

	// ---------------------------------------------------------------- top-10 table
	// Ten rows of rank / name / score / detail, replacing the scene's seven single-line entries
	// (kept hidden; their colours give the gold / silver / bronze of the top three).

	struct HighscoreRow { public Text name, score, detail; }
	HighscoreRow[] rows;
	const float RowTop = 300f, RowStep = 60f;
	static float RowY (int i) { return RowTop - i * RowStep; }

	void BuildHighscoreRows () {
		Transform panel = highscorePanel.transform;
		Font font = highScoreTxt [0].font;
		rows = new HighscoreRow[Leaderboard.Size];
		for (int i = 0; i < Leaderboard.Size; i++) {
			Color c = i < 3 ? highScoreTxt [i].color : Color.white;
			float y = RowY (i);
			// columns fit the narrowest canvas (about 416 units wide), not the 450-unit panel
			Text rank = UiKit.Label (panel, "Rank " + (i + 1), (i + 1).ToString (), font, 26, new Vector2 (-172, y), new Vector2 (40, 50), TextAnchor.MiddleRight);
			rows [i].name = UiKit.Label (panel, "Name " + (i + 1), "", font, 26, new Vector2 (-68, y), new Vector2 (125, 50), TextAnchor.MiddleLeft);
			rows [i].score = UiKit.Label (panel, "Score " + (i + 1), "", font, 26, new Vector2 (55, y), new Vector2 (120, 50), TextAnchor.MiddleRight);
			rows [i].detail = UiKit.Label (panel, "Detail " + (i + 1), "", font, 17, new Vector2 (157, y), new Vector2 (64, 50), TextAnchor.MiddleRight);
			rank.color = rows [i].name.color = rows [i].score.color = c;
			rows [i].detail.color = new Color (c.r, c.g, c.b, 0.7f);
		}
		foreach (Text t in highScoreTxt) t.gameObject.SetActive (false);
	}

	// ---------------------------------------------------------------- volume sliders
	// Under the MUSIC and SOUND rows in settings. The ON/OFF toggles (here and in the pause menu)
	// still switch each fully off; the sliders set the level it comes back at.

	// The settings rows top first, each with the volume slider under it (MUSIC, SOUND) or null.
	readonly List<KeyValuePair<RectTransform, RectTransform>> settingsRows = new List<KeyValuePair<RectTransform, RectTransform>> ();
	GameObject vibrationRow;
	const float RowH = 130f, RowGap = 5f, SliderH = 52f;

	void BuildVolumeSliders () {
		Transform content = settingsPanel.transform.Find ("Settings Scroll View/Viewport/Content");
		var ordered = new System.Collections.Generic.List<RectTransform> ();
		foreach (Transform row in content) ordered.Add ((RectTransform)row);
		ordered.Sort ((a, b) => b.anchoredPosition.y.CompareTo (a.anchoredPosition.y));     // top first
		vibrationRow = vibrationEnabled.GetComponentInParent<Button> (true).transform.parent.gameObject;
		foreach (RectTransform row in ordered) {
			RectTransform holder = null;
			string label = RowLabel (row).ToUpperInvariant ();
			if (label.Contains ("MUSIC") || label.Contains ("SOUND")) {
				bool music = label.Contains ("MUSIC");
				label = music ? "MUSIC" : "SOUND";
				holder = UiKit.Rect (content, label + " Volume", Vector2.zero, new Vector2 (row.sizeDelta.x, SliderH));
				holder.anchorMin = holder.anchorMax = new Vector2 (0.5f, 1f);
				holder.pivot = new Vector2 (0.5f, 1f);
				Text pct = UiKit.Label (holder, "Level", "", MenuFont, 22, new Vector2 (150, 0), new Vector2 (70, SliderH));
				float start = music ? GameAudio.MusicLevel : GameAudio.SoundLevel;
				pct.text = Mathf.RoundToInt (start * 100).ToString () + "%";
				UiKit.Slider (holder, "Slider", new Vector2 (-30, 0), new Vector2 (280, SliderH), start,
					v => {
						if (music) GameAudio.SetMusicLevel (v); else GameAudio.SetSoundLevel (v);
						pct.text = Mathf.RoundToInt (v * 100).ToString () + "%";
					},
					() => { PlayerPrefs.Save (); if (!music) GameAudio.Click (); });       // sample the new sound level
			}
			settingsRows.Add (new KeyValuePair<RectTransform, RectTransform> (row, holder));
		}
		ShowVibrationRow ();
	}

	// The VIBRATION row only while there's something to vibrate (a phone, a pad that rumbles); the
	// rows below close up when it's gone.
	void ShowVibrationRow () {
		bool show = Haptics.Available;
		if (vibrationRow.activeSelf == show && settingsLaidOut) return;
		vibrationRow.SetActive (show);
		LayOutSettings ();
	}
	bool settingsLaidOut;

	void LayOutSettings () {
		settingsLaidOut = true;
		float y = -10f;
		foreach (var r in settingsRows) {
			if (!r.Key.gameObject.activeSelf) continue;
			r.Key.anchoredPosition = new Vector2 (r.Key.anchoredPosition.x, y);
			y -= RowH + RowGap;
			if (r.Value != null) {
				r.Value.anchoredPosition = new Vector2 (r.Key.anchoredPosition.x, y);
				y -= SliderH + RowGap;
			}
		}
		SetHeight (settingsPanel.transform.Find ("Settings Scroll View/Viewport/Content"), -y + 10f);
	}

	static string RowLabel (Transform row) {
		foreach (Text t in row.GetComponentsInChildren<Text> (true))
			if (t.GetComponentInParent<Button> (true) == null) return t.text.Trim ();     // (the panel is inactive at start)
		return "";
	}

	Text MakeTab (Text template, string label, float x, Board which) {
		GameObject go = Instantiate (template.gameObject, template.transform.parent);
		go.name = label + " Tab";
		go.SetActive (true);                         // the template row is hidden behind the new table
		RectTransform rt = (RectTransform)go.transform;
		RectTransform trt = (RectTransform)template.transform;
		rt.sizeDelta = new Vector2 (145f, trt.sizeDelta.y);
		rt.anchoredPosition = new Vector2 (x, trt.anchoredPosition.y - 80f);
		Text t = go.GetComponent<Text> ();
		t.text = label;
		t.alignment = TextAnchor.MiddleCenter;
		t.fontSize = Mathf.RoundToInt (template.fontSize * 0.8f);
		t.resizeTextForBestFit = false;
		t.horizontalOverflow = HorizontalWrapMode.Overflow;
		t.raycastTarget = true;
		// The box (and so the keyboard highlight) hugs the word, so it doesn't cover the tab beside it.
		rt.sizeDelta = new Vector2 (t.preferredWidth + 12f, trt.sizeDelta.y);
		Button b = go.AddComponent<Button> ();
		b.targetGraphic = t;
		b.transition = Selectable.Transition.None;
		b.onClick.AddListener (() => { GameAudio.Click (); board = which; HighScoreDisplay (); });
		return t;
	}

}
