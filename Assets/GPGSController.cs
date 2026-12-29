using UnityEngine;

// Google Play Games was removed (the 2017 plugin no longer works with current Android/Google services;
// originals are in _RemovedPlugins/). Every method is kept so scene/UI references still resolve,
// but the Play Games calls are now no-ops.
public class GPGSController : MonoBehaviour {
	
	[HideInInspector]
	public bool connectedToGooglePlaySevice=false,superAddictAchievementCalled=false;

	void Start () {
		Signup ();
	}

	public void Signup(){
		Debug.Log ("Google Play Games disabled in this build");
	}

	public void ShowAchievementsUI(){ Debug.Log("Achievements unavailable (Play Games disabled)"); }

	public void ShowLeaderBoard(){ Debug.Log("Leaderboard unavailable (Play Games disabled)"); }

	public void PostScoreInLeaderBoard(int score){ }

	// Individual achievement functions (no-ops)
	public void StarterAchievement(){ }
	public void ShamelessAchievement(){ }
	public void FiveInARowAchievement(){ }
	public void SixInARowAchievement(){ }
	public void SevenInARowAchievement(){ }
	public void PointsHunterAchievement(){ }
	public void CenturyOfCenturiesAchievement(){ }
	public void FastAsLightAchievement(){ }
	public void RainbowManiaAchievement(){ }
	public void NotBadAchievement(){ }
	public void CubeHunterAchievement(){ }
	public void CubenemyAchievement(){ }
	public void UltimateDestroyerAchievement(){ }
	public void SuperAddict(){ }
	public void QUBSlayer(int cubesDestroyed){ }

	// Achievements Helper Functions 

	public void InARowAchievementDetermine(int cubesDestroyed){
		if (cubesDestroyed >= 5) {
			FiveInARowAchievement ();
			if (cubesDestroyed >= 6) {
				SixInARowAchievement ();
				if (cubesDestroyed >= 7) {
					SevenInARowAchievement ();
				}
			}
		}
	}

	public void ScoreInAGameAchievementDetermine(int score ,int colours,int speed){
		if(score>2500){
			if (colours == 7) {
				RainbowManiaAchievement ();
			}
			if (speed == 8) {
				FastAsLightAchievement ();
			}
			if (score > 5000) {
				PointsHunterAchievement ();
				if (score > 10000) {
					CenturyOfCenturiesAchievement ();
				}
			}
		}
	}

	public void CubesDestroyedInAGameAchievementDetermine(int cubesDestroyed){
		if (cubesDestroyed>50) {
			NotBadAchievement ();
			if (cubesDestroyed > 100) {
				CubeHunterAchievement ();
				if (cubesDestroyed > 500) {
					CubenemyAchievement ();
					if (cubesDestroyed > 1000) {
						UltimateDestroyerAchievement ();
					}
				}
			}
		}
	}


}
