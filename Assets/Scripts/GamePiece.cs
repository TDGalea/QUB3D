using UnityEngine;
using System.Collections;
using System.Collections.Generic;

// Tumbling-piece movement.
//
// A piece is a straight line of 2-3 cubes laid out from a base cube in direction (dCol, dRow),
// or "standing" up off the board (towards the camera) on top of the base cube.
//   cube i: row = baseRow + dRow*i, col = baseCol + dCol*i, height = standing ? i : 0
//
// Every move is a quarter-turn around one cube (the new base), which stays in its cell:
//   Lying across (dRow == 0)
//     gravity  : drops one row; if any cube is blocked it lands and loose cubes fall on their own
//     left/right: stands up on the leading cube (the one furthest in that direction)
//   Lying up/down (dCol == 0)
//     gravity  : stands up on its lowest cube; lands if the cell below that cube is taken
//     left/right: slides one column
//   Standing
//     gravity  : tips down the board around the base; if it can't, it lands and every cube above
//                the base is destroyed (no score)
//     left/right: tips flat in that direction around the base
public partial class Game {

	int[] pieceColours;              // pieceColours[i] = colour of cube i (cube 0 is the base)
	int baseRow, baseCol, dRow, dCol;
	bool standing, pieceActive;

	Transform pieceRig;              // positioned at the base cube's centre; rotates for tip animations
	readonly List<GameObject> pieceCubes = new List<GameObject> ();
	Vector3 cubeCentreOffset;        // from a cell's tile position to the centre of the cube drawn in it
	bool cubeOffsetMeasured;

	Vector3 animFromPos;
	Quaternion animFromRot = Quaternion.identity;
	float animStart = -1f;
	const float TipTime = 0.12f;

	int PieceLength { get { return pieceColours == null ? 0 : pieceColours.Length; } }
	int CubeRow (int i) { return baseRow + dRow * i; }
	int CubeCol (int i) { return baseCol + dCol * i; }
	int CubeHeight (int i) { return standing ? i : 0; }

	bool CellFree (int row, int col) {
		return row >= 0 && row < (int)mapSize.y && col >= 0 && col < (int)mapSize.x && cellData [row, col] == 0;
	}

	Vector3 TilePosition (int row, int col) {
		return new Vector3 (-mapSize.x / 2 + 0.5f + col, 0, -mapSize.y / 2 + 0.5f + row);
	}

	// ---------------------------------------------------------------- spawning

	void StartWave (bool firstWave = false) {
		controlEnabled = false;
		int n = firstWave ? 2 : nextWaveCubes;
		int[] c = new int[n];
		int[] saved = firstWave ? TakeResumePiece () : null;
		if (saved != null) {
			n = saved.Length;
			c = (int[])saved.Clone ();
		} else if (firstWave) {
			c [0] = RandomColour ();
			for (int i = 1; i < n; i++) {
				do { c [i] = RandomColour (); } while (c [i] == c [i - 1]);
			}
		} else {
			// Preview order matches the old layout: tile 3 sits left of tiles 1 and 2.
			if (n == 2) { c [0] = nextCellData1; c [1] = nextCellData2; }
			else { c [0] = nextCellData3; c [1] = nextCellData1; c [2] = nextCellData2; }
		}

		pieceColours = c;
		baseRow = (int)mapSize.y - 1;
		baseCol = n == 2 ? 3 : 2;
		dRow = 0;
		dCol = 1;
		standing = false;
		SetNewWave ();
		ApplyResumeNext ();

		for (int i = 0; i < n; i++) {
			if (!CellFree (CubeRow (i), CubeCol (i))) {     // no room to spawn: game over
				LandPiece ();
				return;
			}
		}

		BuildPieceView ();
		pieceActive = true;
		piecesPlaced++;
		controlEnabled = true;
		ScheduleFall ();
	}

	// ---------------------------------------------------------------- gravity

	void FallDown () {
		if (!pieceActive) return;
		Vector3 fromPos = PivotPosition ();
		Quaternion fromRot;

		if (standing) {
			if (TipFromStanding (0, -1, out fromRot)) { Animate (fromPos, fromRot); GameAudio.MoveDown (); ScheduleFall (); }
			else LandPiece ();
		}
		else if (dRow == 0) {                                     // lying across: drop a row
			bool clear = true;
			for (int i = 0; i < PieceLength; i++) clear &= CellFree (CubeRow (i) - 1, CubeCol (i));
			if (clear) {
				baseRow--;
				Animate (fromPos, Quaternion.identity);
				GameAudio.MoveDown ();
				ScheduleFall ();
			}
			else LandPiece ();
		}
		else {                                                    // lying up/down: stand up on the lowest cube
			Rebase (0, -1);
			if (CellFree (baseRow - 1, baseCol)) {
				fromPos = PivotPosition ();
				StandUp (out fromRot);
				Animate (fromPos, fromRot);
				GameAudio.MoveDown ();
				ScheduleFall ();
			}
			else LandPiece ();
		}
	}

	// ---------------------------------------------------------------- player moves

	public void HorizontalMoveBtn (int dir) {            // left:-1 ;; right:+1
		if (!controlEnabled || !pieceActive) return;
		Vector3 fromPos = PivotPosition ();
		Quaternion fromRot;

		if (standing) {
			if (!TipFromStanding (dir, 0, out fromRot)) return;
		}
		else if (dRow == 0) {                                     // lying across: stand on the leading cube
			Rebase (dir, 0);
			fromPos = PivotPosition ();
			StandUp (out fromRot);
		}
		else {                                                    // lying up/down: slide a column
			for (int i = 0; i < PieceLength; i++)
				if (!CellFree (CubeRow (i), CubeCol (i) + dir)) return;
			baseCol += dir;
			fromRot = Quaternion.identity;
		}
		PlayMoveSound ();
		Animate (fromPos, fromRot);
	}

	// Player-driven gravity step: apply it now and restart the fall timer.
	// Returns false if there's no active piece afterwards (it landed, or none was active).
	public bool DownStep () {
		if (!controlEnabled || !pieceActive) return false;
		CancelInvoke ("FallDown");
		FallDown ();
		return pieceActive;
	}

	public void DownMoveFaster () {
		if (controlEnabled) fallTimeDelay = copy_FallTimeOffset / 4;
	}

	public void DownMovementNormal () {
		fallTimeDelay = copy_FallTimeOffset;
	}

	// The original game had a rotate button; pieces now only turn by tipping, so this does nothing.
	public void Rotator () { }

	// ---------------------------------------------------------------- tipping helpers

	// Re-express a lying piece so the cube furthest in direction (mCol, mRow) is the base.
	void Rebase (int mCol, int mRow) {
		int n = PieceLength;
		if (n < 2 || standing) return;
		bool lastLeads = (dCol * mCol + dRow * mRow) > 0;   // cubes extend in the move direction
		if (!lastLeads) return;
		int newRow = CubeRow (n - 1), newCol = CubeCol (n - 1);
		System.Array.Reverse (pieceColours);
		pieceCubes.Reverse ();            // keep each visible cube paired with its colour
		baseRow = newRow;
		baseCol = newCol;
		dRow = -dRow;
		dCol = -dCol;
	}

	// Lying piece (already rebased) folds up onto its base.
	void StandUp (out Quaternion fromRot) {
		fromRot = Quaternion.Inverse (Quaternion.FromToRotation (WorldDir (dCol, dRow), Vector3.up));
		standing = true;
		dRow = 0;
		dCol = 0;
	}

	// Standing piece tips flat towards (mCol, mRow) around its base, if there's room.
	bool TipFromStanding (int mCol, int mRow, out Quaternion fromRot) {
		fromRot = Quaternion.identity;
		for (int i = 1; i < PieceLength; i++)
			if (!CellFree (baseRow + mRow * i, baseCol + mCol * i)) return false;
		fromRot = Quaternion.Inverse (Quaternion.FromToRotation (Vector3.up, WorldDir (mCol, mRow)));
		standing = false;
		dRow = mRow;
		dCol = mCol;
		return true;
	}

	static Vector3 WorldDir (int col, int row) { return new Vector3 (col, 0, row); }

	// ---------------------------------------------------------------- landing

	void LandPiece () {
		OnPieceLanded ();
		pieceActive = false;
		controlEnabled = false;
		CancelInvoke ("FallDown");
		GameAudio.Land ();

		int keep = standing ? 1 : PieceLength;            // a piece that lands standing loses its upper cubes
		for (int i = keep; i < PieceLength; i++) {
			Vector3 pos = pieceCubes.Count > i ? pieceCubes [i].transform.position : TilePosition (baseRow, baseCol);
			SpawnExplosion (pieceColours [i], pos);
			GameAudio.CubeDestroyed ();
			Haptics.CubeDestroyed ();
		}

		Vector2 checkCell = new Vector2 (baseRow, baseCol);
		for (int i = 0; i < keep; i++) {
			int r = CubeRow (i), c = CubeCol (i);
			if (r < 0 || r >= (int)mapSize.y || c < 0 || c >= (int)mapSize.x) continue;
			cellData [r, c] = pieceColours [i];
			if (r == (int)mapSize.y - 1) checkCell = new Vector2 (r, c);   // landed in the top row: game over
		}
		ClearPieceView ();
		Check (checkCell, true);
	}

	// ---------------------------------------------------------------- drawing the active piece

	void BuildPieceView () {
		ClearPieceView ();
		if (pieceRig == null) pieceRig = new GameObject ("Active Piece").transform;
		for (int i = 0; i < PieceLength; i++) {
			GameObject cube = (Instantiate (tile, Vector3.zero, Quaternion.identity) as Transform).gameObject;
			Renderer quad = cube.GetComponent<Renderer> ();
			if (quad != null) quad.enabled = false;            // just the cube, not the grid square
			cube.transform.localScale = Vector3.one * (1 - outlinePercent);
			CellDataDisplayer (cube, pieceColours [i]);
			cube.transform.SetParent (pieceRig, false);
			pieceCubes.Add (cube);
		}
		MeasureCubeOffset ();
		animStart = -1f;
		LayoutPiece ();
		pieceRig.position = PivotPosition ();
		pieceRig.rotation = Quaternion.identity;
	}

	void ClearPieceView () {
		foreach (GameObject g in pieceCubes) Destroy (g);
		pieceCubes.Clear ();
	}

	// Find where the visible cube sits relative to its tile, so tips pivot around the cube's centre.
	void MeasureCubeOffset () {
		if (cubeOffsetMeasured || pieceCubes.Count == 0) return;
		GameObject probe = pieceCubes [0];
		probe.transform.SetParent (null, false);
		probe.transform.position = Vector3.zero;
		probe.transform.rotation = Quaternion.Euler (Vector3.right * 90);
		Bounds b = new Bounds ();
		bool any = false;
		foreach (Renderer r in probe.GetComponentsInChildren<Renderer> ()) {
			if (!r.enabled || r == probe.GetComponent<Renderer> ()) continue;
			if (!any) { b = r.bounds; any = true; } else b.Encapsulate (r.bounds);
		}
		cubeCentreOffset = any ? b.center : new Vector3 (0, 0.5f, 0);
		cubeOffsetMeasured = true;
		probe.transform.SetParent (pieceRig, false);
	}

	Vector3 PivotPosition () {
		return TilePosition (baseRow, baseCol) + cubeCentreOffset;
	}

	// Place each cube relative to the rig (which sits at the base cube's centre).
	void LayoutPiece () {
		for (int i = 0; i < pieceCubes.Count; i++) {
			Vector3 offset = new Vector3 (dCol * i, CubeHeight (i), dRow * i);
			pieceCubes [i].transform.localPosition = offset - cubeCentreOffset;
			pieceCubes [i].transform.localRotation = Quaternion.Euler (Vector3.right * 90);
		}
	}

	// Snap the cubes to the new state, then ease the rig from the old pose to the new one.
	void Animate (Vector3 fromPos, Quaternion fromRot) {
		LayoutPiece ();
		animFromPos = fromPos;
		animFromRot = fromRot;
		animStart = Time.time;
		UpdatePieceAnimation ();
	}

	void Update () {
		if (!gameOver) playTime += Time.deltaTime;      // nothing while paused (time scale 0)
		UpdateLevelPulse ();
		UpdateColourPick ();
		UpdatePieceAnimation ();
	}

	void UpdatePieceAnimation () {
		if (pieceRig == null || !pieceActive) return;
		Vector3 target = PivotPosition ();
		if (animStart < 0) { pieceRig.position = target; pieceRig.rotation = Quaternion.identity; return; }
		float t = Mathf.Clamp01 ((Time.time - animStart) / Mathf.Min (TipTime, fallTimeDelay * 0.8f));
		float e = 1 - (1 - t) * (1 - t);                           // ease out
		pieceRig.position = Vector3.Lerp (animFromPos, target, e);
		pieceRig.rotation = Quaternion.Slerp (animFromRot, Quaternion.identity, e);
		if (t >= 1) animStart = -1f;
	}

	void PlayMoveSound () { GameAudio.MoveHoriz (); }
}
