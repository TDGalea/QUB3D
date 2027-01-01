using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.UI;

public partial class Game : MonoBehaviour {   // piece movement lives in GamePiece.cs

	public Transform tile;
	public Vector2 mapSize;
	[Range(0,1)]
	public float outlinePercent;
	public Text scoreText;
	public GameObject nextTile1, nextTile2, nextTile3, popUpTxtCanvas,scoreTxtGameObj;
	public GameObject[] explosions;
	public AudioClip cubeDestroyAudio, gameOverAudio,stompAudio;

	public Color colorStart = Color.red;
	public Color colorEnd = Color.green;
	public float duration = 1.0F;

	[HideInInspector]
	public int score=0,baseScore=20,scoreMultiplier=2;   // for speed of 1 and 4 colours
	[HideInInspector]
	public List<int> cellDataDisplay;           // Just for dispaly purpose of realtime value of cells and direct communication with cell game object
	// as both are stored in 1D Lists
	[HideInInspector]
	public int[,] cellData=new int[20,20];   //arbitury size to encompass all elements in a 20*20 grid at max ; All modifications to cell data are made here first
	[HideInInspector]
	public List<GameObject> cell;
	[HideInInspector]
	public List<Vector2> adjSameDataCells;    // List of 2D adj indices having same data as found in checked indice  (Modified by Check() )
	[HideInInspector]
	public List<Renderer> rend;

	int colours,adjCellThreshold = 4;
	float fallTimeDelay ;

	private bool gameOver = false,controlEnabled=false;
	private int nextCellData1,nextCellData2,nextCellData3,nextWaveCubes;    // configration Stores Rotation configration of a wave 
	private float copy_FallTimeOffset;       // A variable storing fallTimeDelay data .it is never modified and is used to keep fallTimeDelay secure
	private Animator scoreTxtAnimator;

	AudioSource aud;
	GameController gameControllerScript;                  // To assign game level variables
	LevelController levelControllerScript;                // To call game over() 

	void Awake(){
		levelControllerScript = GameObject.FindGameObjectWithTag ("LevelDataController").GetComponent<LevelController> ();
		gameControllerScript = GameObject.FindGameObjectWithTag ("GameDataController").GetComponent<GameController> ();
		levelControllerScript.gameScript = this.gameObject.GetComponent<Game> ();
		practiceSpeed = GameMode.PracticeSpeed;
		practiceColours = GameMode.PracticeColours;
		if (LoadResume ()) {
			// continuing a saved game: LoadResume set the level / practice settings
		} else if (GameMode.Practice) {
			colours = practiceColours;
			fallTimeDelay = GameMode.SpeedToDelay (practiceSpeed);
		} else {
			level = 1;
			colours = GameMode.LevelColours (level);
			fallTimeDelay = GameMode.LevelDelay (level);
		}
	}

	void Start () {
		aud = GetComponent<AudioSource> ();
		scoreTxtAnimator = scoreTxtGameObj.GetComponent<Animator> ();
		copy_FallTimeOffset = fallTimeDelay;
		scoreText.text = "0";
		CreateLevelText ();
		if (!ScreenShape.Wide) AvoidCutout ();          // (widescreen moves the score beside the board)

		// Swipe controls replace the on-screen buttons; CameraFit keeps the board on narrow screens.
		if (GetComponent<SwipeControls> () == null) gameObject.AddComponent<SwipeControls> ();
		Camera gameCam = Camera.main != null ? Camera.main : FindFirstObjectByType<Camera> ();
		if (gameCam != null && gameCam.GetComponent<CameraFit> () == null) {
			CameraFit fit = gameCam.gameObject.AddComponent<CameraFit> ();
			fit.boardSize = mapSize;
		}

		GenerateMap ();
		hud = SpecialsHud.Create (this, scoreText);      // after the board exists (icons take the cube colours)
		UpdateLevelText ();                              // a continued game may start above level 1
		UiSkin.Apply (scoreText.canvas.rootCanvas.transform);
		foreach (string n in new[] { "Vibration Enabler Btn", "Vibration Disabler Btn" }) {      // match the other pause toggles
			Transform t = FindDeep (scoreText.canvas.rootCanvas.transform, n);
			if (t != null) ((RectTransform)t).sizeDelta = new Vector2 (100f, 100f);
		}
		ApplyDebugSpecials ();
	}

	void LateUpdate(){            // Update cell GameObject realtime 
		if (!gameOver) { SyncCellDisplay (); PulsePickedColour (); }
	}

	void SyncCellDisplay () {
		int cl = 0;           // control variable to keep track of cells      
		float lerp = Mathf.PingPong(Time.time, duration) / duration;
		for (int y = 0; y < mapSize.y; y++) {
			for (int x = 0; x < mapSize.x; x++) {
				cellDataDisplay [cl] = cellData [y, x];   // Assign orignal/modified cell data to display cell daya for display in inspector
				CellDataDisplayer(cell[cl],cellDataDisplay[cl]);
				rend[cl].material.color = Color.Lerp(colorStart, colorEnd, lerp);
				cl++;
			}
		}
	}

	// The bright edge colour of a cube colour index (1..7), read from the tile prefab's cube "Cover" material.
	Color CubeColour (int data) {
		if (data < 1 || cell.Count == 0) return SquareOutline.GlowColour;
		Transform cube = cell [0].transform.GetChild (data - 1);
		Transform cover = cube.Find ("Cover");
		Renderer r = (cover != null ? cover : cube).GetComponentInChildren<Renderer> (true);
		return r != null && r.sharedMaterial != null && r.sharedMaterial.HasProperty ("_Color") ? r.sharedMaterial.color : SquareOutline.GlowColour;
	}

	public void CellDataDisplayer(GameObject cell,int data){
		switch (data) {        
		case 0:
			cell.transform.GetChild(0).gameObject.SetActive(false);
			cell.transform.GetChild(1).gameObject.SetActive(false);
			cell.transform.GetChild(2).gameObject.SetActive(false);
			cell.transform.GetChild(3).gameObject.SetActive(false);
			cell.transform.GetChild(4).gameObject.SetActive(false);
			cell.transform.GetChild(5).gameObject.SetActive(false);
			cell.transform.GetChild(6).gameObject.SetActive(false);
			break;
		case 1:
			cell.transform.GetChild(0).gameObject.SetActive(true);
			cell.transform.GetChild(1).gameObject.SetActive(false);
			cell.transform.GetChild(2).gameObject.SetActive(false);
			cell.transform.GetChild(3).gameObject.SetActive(false);
			cell.transform.GetChild(4).gameObject.SetActive(false);
			cell.transform.GetChild(5).gameObject.SetActive(false);
			cell.transform.GetChild(6).gameObject.SetActive(false);
			break;
		case 2:
			cell.transform.GetChild(0).gameObject.SetActive(false);
			cell.transform.GetChild(1).gameObject.SetActive(true);
			cell.transform.GetChild(2).gameObject.SetActive(false);
			cell.transform.GetChild(3).gameObject.SetActive(false);
			cell.transform.GetChild(4).gameObject.SetActive(false);
			cell.transform.GetChild(5).gameObject.SetActive(false);
			cell.transform.GetChild(6).gameObject.SetActive(false);
			break;
		case 3:
			cell.transform.GetChild(0).gameObject.SetActive(false);
			cell.transform.GetChild(1).gameObject.SetActive(false);
			cell.transform.GetChild(2).gameObject.SetActive(true);
			cell.transform.GetChild(3).gameObject.SetActive(false);
			cell.transform.GetChild(4).gameObject.SetActive(false);
			cell.transform.GetChild(5).gameObject.SetActive(false);
			cell.transform.GetChild(6).gameObject.SetActive(false);
			break;
		case 4:
			cell.transform.GetChild(0).gameObject.SetActive(false);
			cell.transform.GetChild(1).gameObject.SetActive(false);
			cell.transform.GetChild(2).gameObject.SetActive(false);
			cell.transform.GetChild(3).gameObject.SetActive(true);
			cell.transform.GetChild(4).gameObject.SetActive(false);
			cell.transform.GetChild(5).gameObject.SetActive(false);
			cell.transform.GetChild(6).gameObject.SetActive(false);
			break;
		case 5:
			cell.transform.GetChild(0).gameObject.SetActive(false);
			cell.transform.GetChild(1).gameObject.SetActive(false);
			cell.transform.GetChild(2).gameObject.SetActive(false);
			cell.transform.GetChild(3).gameObject.SetActive(false);
			cell.transform.GetChild(4).gameObject.SetActive(true);
			cell.transform.GetChild(5).gameObject.SetActive(false);
			cell.transform.GetChild(6).gameObject.SetActive(false);
			break;
		case 6:
			cell.transform.GetChild(0).gameObject.SetActive(false);
			cell.transform.GetChild(1).gameObject.SetActive(false);
			cell.transform.GetChild(2).gameObject.SetActive(false);
			cell.transform.GetChild(3).gameObject.SetActive(false);
			cell.transform.GetChild(4).gameObject.SetActive(false);
			cell.transform.GetChild(5).gameObject.SetActive(true);
			cell.transform.GetChild(6).gameObject.SetActive(false);
			break;
		case 7:
			cell.transform.GetChild(0).gameObject.SetActive(false);
			cell.transform.GetChild(1).gameObject.SetActive(false);
			cell.transform.GetChild(2).gameObject.SetActive(false);
			cell.transform.GetChild(3).gameObject.SetActive(false);
			cell.transform.GetChild(4).gameObject.SetActive(false);
			cell.transform.GetChild(5).gameObject.SetActive(false);
			cell.transform.GetChild(6).gameObject.SetActive(true);
			break;
		default:
			cell.transform.GetChild(0).gameObject.SetActive(false);
			cell.transform.GetChild(1).gameObject.SetActive(false);
			cell.transform.GetChild(2).gameObject.SetActive(false);
			cell.transform.GetChild(3).gameObject.SetActive(false);
			cell.transform.GetChild(4).gameObject.SetActive(false);
			cell.transform.GetChild(5).gameObject.SetActive(false);
			cell.transform.GetChild(6).gameObject.SetActive(false);
			break;
		}
	}

	void SetNewWave(){
		int currentCell1Data = pieceColours [0];
		nextTile3.gameObject.SetActive (true);
		nextWaveCubes=2;   // pieces are always pairs (3-cube pieces were hard to follow once they tumble)
		switch (nextWaveCubes) {
		case 2:
			nextCellData1 = RandomColour ();
			CellDataDisplayer (nextTile1, nextCellData1);
			do {
				nextCellData2 = RandomColour ();
			} while((nextCellData2 == nextCellData1)&&(nextCellData2==currentCell1Data));
			CellDataDisplayer (nextTile2, nextCellData2);
			nextTile3.gameObject.SetActive (false);
			break;
		case 3:
			nextCellData1 = RandomColour ();
			CellDataDisplayer (nextTile1, nextCellData1);
			do {
				nextCellData2 = RandomColour ();
			} while((nextCellData2 == nextCellData1)&&(nextCellData2==currentCell1Data));
			CellDataDisplayer (nextTile2, nextCellData2);
			do {
				nextCellData3 = RandomColour ();
			} while(nextCellData3 == nextCellData1);
			CellDataDisplayer (nextTile3, nextCellData3);
			break;
		}
	}


	void Check(Vector2 checkingCell,bool primaryCheck=false){
		if ((primaryCheck) && (checkingCell.x == mapSize.y - 1) && (!gameOver)) {    // if game over
			gameOver = true;
			Haptics.GameOver ();
			GameAudio.GameEnd ();
			nextTile1.SetActive(false);
			nextTile2.SetActive (false);
			levelControllerScript.GameOver (score);
		} 
		else if (primaryCheck) {   // a piece just landed: settle loose cubes, then look for clusters
			StartCoroutine (DestroyerUpdate (checkingCell));
		}
		else {            // flood fill: adjSameDataCells = cubes connected to checkingCell with its colour
			adjSameDataCells.Clear ();
			adjSameDataCells.Add (checkingCell);
			int[,] tempCellData = new int[20, 20];      // A copy of cell data array
			int checkData;                           // Data contained in checking cell
			System.Array.Copy (cellData, tempCellData, cellData.Length);
			checkData = tempCellData [(int)(checkingCell.x), (int)(checkingCell.y)];
			for (int ckcl = 0; ckcl < adjSameDataCells.Count; ckcl++) {   // Loop from 0 to last indice of adjecent same data indices list 

				checkingCell = adjSameDataCells [ckcl];    // Assign Checking cell 

				if (tempCellData [(int)(checkingCell.x), (int)(checkingCell.y)] == checkData) {
					// Checking
					if (((checkingCell.x + 1) < mapSize.y) && (checkData == tempCellData [(int)(checkingCell.x + 1), (int)(checkingCell.y)])) {   //Check Up
						Vector2 addIndice = new Vector2 ((checkingCell.x + 1), checkingCell.y);
						adjSameDataCells.Add (addIndice);
					}
					if (((checkingCell.x) > 0) && (checkData == tempCellData [(int)(checkingCell.x - 1), (int)(checkingCell.y)])) {   //Check Down
						Vector2 addIndice = new Vector2 ((checkingCell.x - 1), checkingCell.y);
						adjSameDataCells.Add (addIndice);
					}
					if (((checkingCell.y + 1) < mapSize.x) && (checkData == tempCellData [(int)(checkingCell.x), (int)(checkingCell.y + 1)])) {   //Check Right
						Vector2 addIndice = new Vector2 (checkingCell.x, (checkingCell.y + 1));
						adjSameDataCells.Add (addIndice);
					}
					if (((checkingCell.y) > 0) && (checkData == tempCellData [(int)(checkingCell.x), (int)(checkingCell.y - 1)])) {   //Check Left
						Vector2 addIndice = new Vector2 (checkingCell.x, (checkingCell.y - 1));
						adjSameDataCells.Add (addIndice);
					}
					// Checking over
					tempCellData [(int)(checkingCell.x), (int)(checkingCell.y)] = -1;    //Assign data to checked indice =-1 (Prevent indice being added twice)
				}
			}
			adjSameDataCells = adjSameDataCells.Distinct ().ToList ();   // make elements in the list distinct 

			destroy = adjSameDataCells.Count >= adjCellThreshold;     // a cluster of 4+ same-coloured cubes
		}
	} 


	bool destroy ;
	[HideInInspector]
	public List<GameObject> createdExplosions;

	// After a piece lands: let any unsupported cube (e.g. a partner left hanging) fall first, then look for
	// clusters; clear one, settle again, repeat (chains). Finally spawn the next piece.
	IEnumerator DestroyerUpdate (Vector2 landedCell) {
		yield return StartCoroutine (ResolveBoard (landedCell));
		StartWave ();
	}

	// Settle loose cubes, clear a cluster, repeat until nothing more clears (chains score more each step).
	IEnumerator ResolveBoard (Vector2 firstCell) {
		int chainStep = 0;
		while (true) {
			yield return StartCoroutine (Settle ());
			if (!FindCluster (firstCell)) break;
			chainStep++;
			yield return StartCoroutine (ClearCluster (chainStep));
		}
		destroy = false;
	}

	// Drops every floating cube as far as it goes. All of them fall together, one row per step,
	// so a whole tower comes down as one. Scanning upward, a cube moved down leaves a gap that the
	// cube above it moves into in the same step; each cube still moves at most one row per step.
	IEnumerator Settle () {
		while (true) {
			bool moved = false;
			for (int m = 1; m < mapSize.y; m++)
				for (int n = 0; n < mapSize.x; n++) {
					if (cellData [m,n] == 0 || cellData [m-1,n] != 0) continue;
					cellData [m-1,n] = cellData [m,n];
					cellData [m,n] = 0;
					moved = true;
				}
			if (!moved) yield break;
			yield return new WaitForSeconds (SettleStepTime);
		}
	}

	// Fills adjSameDataCells with a clearable cluster, checking the landing cell first. False if none.
	bool FindCluster (Vector2 first) {
		if (cellData [(int)first.x, (int)first.y] != 0) {
			destroy = false;
			Check (first, false);
			if (destroy) return true;
		}
		for (int m = 0; m < mapSize.y; m++)
			for (int n = 0; n < mapSize.x; n++) {
				if (cellData [m,n] == 0) continue;
				destroy = false;
				Check (new Vector2 (m, n), false);
				if (destroy) return true;
			}
		return false;
	}

	IEnumerator ClearCluster (int chainStep) {
		SyncCellDisplay ();   // make sure just-landed cubes are drawn before measuring/colouring anything

		// 2x2 squares inside the cluster get a glowing outline straight away (and count towards the future powerup meter)
		List<Vector2Int> squares = FindSquares (adjSameDataCells);
		List<SquareOutline> outlines = new List<SquareOutline> ();
		foreach (Vector2Int sq in squares) outlines.Add (SquareOutline.Create (SquareBounds (sq), CubeColour (cellData [sq.x, sq.y])));
		AddPower (squares.Count);

		yield return new WaitForSeconds (ClearStartDelay);
		for (int ind = 0; ind < adjSameDataCells.Count; ind++) {
			if (ind > 0) yield return new WaitForSeconds (CubeDestroyInterval);
			int r = (int)adjSameDataCells [ind].x, c = (int)adjSameDataCells [ind].y;
			SpawnExplosion (cellData [r, c], cell [r * (int)mapSize.x + c].transform.position);
			if (ind == 0 && squares.Count > 0) GameAudio.Destroy2x2 ();
			GameAudio.CubeDestroyed ();              // one per cube
			Haptics.CubeDestroyed ();
			cellData [r, c] = 0;
		}
		int addScore = GameMode.ClearScore (adjSameDataCells.Count, chainStep);
		scoreTxtAnimator.SetTrigger ("Inc");
		GameObject popUpCanv = Instantiate (popUpTxtCanvas, transform.position, Quaternion.identity) as GameObject;
		PopUpTxtScript popUpScript = popUpCanv.GetComponent<PopUpTxtScript> ();
		popUpScript.addScore = addScore;
		AddScore (addScore);

		foreach (SquareOutline o in outlines) if (o != null) o.FadeOut (ClearEndDelay);
		yield return new WaitForSeconds (ClearEndDelay);
		destroy = false;
	}


	// ---------------------------------------------------------------- mode, level & score

	[HideInInspector]
	public int level = 1;                     // arcade level (stays 1 in practice)
	// For the global leaderboard's sanity checks: seconds played (pauses left out) and pieces dropped in.
	[HideInInspector] public float playTime;
	[HideInInspector] public int piecesPlaced;
	Text levelText;
	float levelPulseStart = -1f;

	int RandomColour () { return GameMode.ColourAt (Random.Range (0, colours)); }

	public void AddScore (int points) {
		score += points;
		scoreText.text = score.ToString ();
		if (!GameMode.Practice) {
			int newLevel = GameMode.LevelForScore (score);
			if (newLevel > level) SetLevel (newLevel);
		}
	}

	void SetLevel (int newLevel) {
		level = newLevel;
		colours = GameMode.LevelColours (level);
		fallTimeDelay = copy_FallTimeOffset = GameMode.LevelDelay (level);
		UpdateLevelText ();
		levelPulseStart = Time.time;
	}

	// A small line under the score: "LEVEL n" in arcade, "PRACTICE" in practice. Cloned from the score text.
	void CreateLevelText () {
		GameObject go = Instantiate (scoreText.gameObject, scoreText.transform.parent);
		go.name = "Level Text";
		foreach (Animator a in go.GetComponentsInChildren<Animator> ()) Destroy (a);
		levelText = go.GetComponent<Text> ();
		levelText.fontSize = Mathf.Max (10, Mathf.RoundToInt (scoreText.fontSize * 0.45f));
		levelText.color = new Color (1f, 1f, 1f, 0.75f);
		levelText.raycastTarget = false;
		RectTransform rt = go.GetComponent<RectTransform> ();
		RectTransform srt = scoreText.GetComponent<RectTransform> ();
		rt.anchoredPosition = srt.anchoredPosition + new Vector2 (0, -srt.sizeDelta.y);
		rt.sizeDelta = new Vector2 (srt.sizeDelta.x * 2f, srt.sizeDelta.y * 0.6f);
		UpdateLevelText ();
	}

	// On phones with a camera hole or notch in the screen, move the score (and level) down just
	// far enough that the top of the digits clears the area Android reports for it (which already
	// has a little room below the camera itself). Phones without a cutout are left alone.
	void AvoidCutout () {
		Rect[] cuts = Screen.cutouts;
		if (cuts == null || cuts.Length == 0) return;
		Canvas canvas = scoreText.canvas.rootCanvas;
		Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
		RectTransform srt = scoreText.rectTransform;
		Canvas.ForceUpdateCanvases ();
		Vector3[] c = new Vector3[4];
		srt.GetWorldCorners (c);
		Vector2 bl = RectTransformUtility.WorldToScreenPoint (cam, c [0]);
		Vector2 tr = RectTransformUtility.WorldToScreenPoint (cam, c [2]);
		float pxPerUnit = (tr.y - bl.y) / srt.rect.height;
		float glyphTop = DigitTopOnScreen (cam, tr.y);
		float shift = 0f;
		foreach (Rect r in cuts) {
			if (r.xMax < bl.x || r.xMin > tr.x) continue;              // not above the score
			shift = Mathf.Max (shift, glyphTop - r.yMin);
		}
		if (shift <= 0f) return;
		Vector2 d = new Vector2 (0, -shift / pxPerUnit);
		srt.anchoredPosition += d;
		if (levelText != null) levelText.rectTransform.anchoredPosition += d;
	}

	// Screen y of the top of the score's digits, from the laid-out text ("0" has full digit height).
	float DigitTopOnScreen (Camera cam, float fallback) {
		TextGenerator gen = scoreText.cachedTextGenerator;
		if (gen == null || gen.vertexCount == 0) return fallback;
		float top = float.MinValue;
		foreach (UIVertex v in gen.verts) top = Mathf.Max (top, v.position.y);
		Vector3 world = scoreText.rectTransform.TransformPoint (new Vector3 (0, top / scoreText.pixelsPerUnit, 0));
		return RectTransformUtility.WorldToScreenPoint (cam, world).y;
	}

	static Transform FindDeep (Transform t, string name) {
		if (t.name == name) return t;
		foreach (Transform c in t) { Transform f = FindDeep (c, name); if (f != null) return f; }
		return null;
	}

	void UpdateLevelText () {
		if (levelText == null) return;
		levelText.text = GameMode.Practice ? "PRACTICE" : "LEVEL " + level;
	}

	void UpdateLevelPulse () {
		if (levelText == null || levelPulseStart < 0) return;
		float t = (Time.time - levelPulseStart) / 0.6f;                 // brief pop on level up
		float s = t >= 1f ? 1f : 1f + 0.5f * Mathf.Sin (t * Mathf.PI);
		levelText.transform.localScale = Vector3.one * s;
		if (t >= 1f) levelPulseStart = -1f;
	}

	// ---------------------------------------------------------------- clear timing & 2x2 squares

	const float ClearStartDelay = 0.25f;      // landing -> first cube destroyed
	const float CubeDestroyInterval = 0.0625f; // between each cube's destroy
	const float SettleStepTime = 0.05f;       // a loose cube falling one row
	const float ClearEndDelay = 0.25f;        // last destroy -> blocks above fall (2x2 outline fades out here)


	// Non-overlapping 2x2 squares inside a cluster, as their lowest (row, col) corner.
	static List<Vector2Int> FindSquares (List<Vector2> cluster) {
		HashSet<Vector2Int> cells = new HashSet<Vector2Int> ();
		foreach (Vector2 c in cluster) cells.Add (new Vector2Int ((int)c.x, (int)c.y));
		HashSet<Vector2Int> used = new HashSet<Vector2Int> ();
		List<Vector2Int> squares = new List<Vector2Int> ();
		List<Vector2Int> sorted = cells.OrderBy (c => c.x).ThenBy (c => c.y).ToList ();
		foreach (Vector2Int c in sorted) {
			Vector2Int[] quad = { c, c + new Vector2Int (1, 0), c + new Vector2Int (0, 1), c + new Vector2Int (1, 1) };
			if (quad.All (q => cells.Contains (q) && !used.Contains (q))) {
				foreach (Vector2Int q in quad) used.Add (q);
				squares.Add (c);
			}
		}
		return squares;
	}

	// World-space bounds of the four cubes in a square, from their meshes (works whether or not
	// the cube objects have been switched on yet this frame).
	Bounds SquareBounds (Vector2Int corner) {
		bool any = false;
		Bounds b = new Bounds ();
		for (int dr = 0; dr <= 1; dr++)
			for (int dc = 0; dc <= 1; dc++) {
				int r = corner.x + dr, c = corner.y + dc;
				Transform t = cell [r * (int)mapSize.x + c].transform;
				int data = cellData [r, c];
				if (data >= 1 && data <= t.childCount)
					foreach (MeshFilter mf in t.GetChild (data - 1).GetComponentsInChildren<MeshFilter> (true)) {
						if (mf.sharedMesh == null) continue;
						Bounds mb = mf.sharedMesh.bounds;
						for (int k = 0; k < 8; k++) {
							Vector3 local = mb.center + Vector3.Scale (mb.extents, new Vector3 ((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1));
							Vector3 w = mf.transform.TransformPoint (local);
							if (!any) { b = new Bounds (w, Vector3.zero); any = true; } else b.Encapsulate (w);
						}
					}
				Bounds tileBox = new Bounds (t.position + Vector3.up * 0.5f, new Vector3 (0.9f, 1f, 0.9f));   // fallback
				if (!any) { b = tileBox; any = true; }
			}
		return b;
	}

	public void GenerateMap(){
		int cellCount = 0;
		cellDataDisplay.Clear ();
		GameObject newTile;
		string holderName = "Generated Map";
		Transform mapHolder = new GameObject (holderName).transform;
		mapHolder.parent = transform;
		for (int y = 0; y < mapSize.y; y++) {
			for (int x = 0; x < mapSize.x; x++) {
				Vector3 tilePosition = new Vector3 (-mapSize.x / 2 + 0.5f + x, 0, -mapSize.y/2 + 0.5f + y);
				newTile = (Instantiate (tile, tilePosition, Quaternion.Euler (Vector3.right * 90))as Transform).gameObject;
				newTile.transform.localScale = Vector3.one * (1 - outlinePercent);
				newTile.transform.parent = mapHolder; 
				cell.Add (newTile);
				Renderer tempRend = cell[cellCount].gameObject.GetComponent<Renderer>();
			// The tile material is a perfect mirror (metallic 1, smoothness 1). Under Unity 6 there's no
			// baked reflection for it to show, so it rendered pure black; make it a plain lit surface.
			tempRend.material.mainTexture = GridTexture ();
			tempRend.material.SetFloat ("_Metallic", 0f);
			tempRend.material.SetFloat ("_Glossiness", 0f);
				rend.Add (tempRend);
				cellCount++;
				cellDataDisplay.Add (0);
				cellData [y, x] = 0;
			}
		}
		if (resume != null) {
			ApplyResumeBoard ();
			StartCoroutine (ResumePlay ());
		} else {
			StartWave (true);
		}
	}

	// The original grid texture has ~1px lines on a 200px tile, which vanish once the cells are
	// drawn small (tall phones / CameraFit). This draws the same black-with-outline tile with lines
	// thick enough to survive mipmapping.
	static Texture2D gridTex;
	static Texture2D GridTexture(){
		if (gridTex != null) return gridTex;
		const int size = 128, border = 4;
		gridTex = new Texture2D (size, size, TextureFormat.RGBA32, true);
		Color32[] px = new Color32[size * size];
		for (int y = 0; y < size; y++)
			for (int x = 0; x < size; x++) {
				bool edge = x < border || y < border || x >= size - border || y >= size - border;
				px [y * size + x] = edge ? new Color32 (255, 255, 255, 255) : new Color32 (0, 0, 0, 0);
			}
		gridTex.SetPixels32 (px);
		gridTex.wrapMode = TextureWrapMode.Clamp;
		gridTex.filterMode = FilterMode.Trilinear;
		gridTex.anisoLevel = 8;
		gridTex.Apply (true, true);
		return gridTex;
	}

}
