<div align="center">
	<h1>
		QUB3D<br/>
		<sub>The Puzzle Game You've Played Before</sub>
	</h1>
	<div style="display: flex; justify-content: space-between;">
		<img src="Screenshots/1.%20Main%20Menu.png?raw=true" alt="Main Menu" width="20%" margin="16px"/>
		<img src="Screenshots/6.%202x2%20Clear.png?raw=true" alt="2x2 Clear" width="20%" margin="16px"/>
		<img src="Screenshots/7.%20Red%20Special%20Clear.png?raw=true" alt="Red Special Clear" width="20%" margin="16px"/>
		<img src="Screenshots/9.%20High%20Score%20Entry.png?raw=true" alt="Leaderboard Entry" width="20%" margin="16px"/>
		<br/>
		<a href="Screenshots/">More screenshots here</a>
	</div>
</div>
<hr/>

Since the day I first discovered QUB3D in the world of Bowling Simulator 2008, I'd always wished for a way to play it without needing to wake Niko and drive to the Homebrew Cafe. Porting the game to Android made the most sense, but it always felt beyond my reach.

Then I discovered [adibakshi28](https://github.com/adibakshi28/QUB3D-Android.git)'s attempt to do exactly that. It was too old to compile and run at first, so Claude helped there. Then I thought "wait, if I'm already using Claude to fix it... why can't I improve upon it?"

So yes - first thing's second: this is fully vibe coded after forking. I'm sorry, but I simply don't have the time to dive into things and burn my brain out like I used to.  
I believe adibakshi28 had built their version long before vibe coding was even a thing, so I don't believe theirs was.  
Plenty of back and forth has happened to make my pedantic self happy with the game's look, feel, mechanics, even sound - so I hope you'll forgive me.

_Anyway..._

QUB3D is a stupidly addictive (hence wanting to make it standalone) 3D puzzle game, where you must strategically place blocks to form groups of four, to prevent them stacking to the top of the grid.  
Think of a particular Russian block stacking game, but with quirky movement and the clearing condition being four touching blocks of the same colour, rather than a full horizontal line.  
I've aimed to replicate the gameplay and feel of the original QUB3D, without being too on-the-nose about it. 

The game is still built on Unity, and is currently targeting Android first. I may introduce some extra ports in the future, but obviously feel free to clone/fork and do so yourself.

Huge thank you to [adibakshi28](https://github.com/adibakshi28/QUB3D-Android.git) for creating the basis from which I've built upon.  
While I'm sure Claude could've done it without, it surely would have taken a lot longer. They've provided a fantastic foundation to get to where this is now.  

---

### Features:
- **Arcade mode:**  
  Aims to replicate the original gameplay.  
  Starting at the slowest speed, with three colours.
  The level rises with your score, getting faster and adding colours up to level 16.
- **Practice mode:**  
  Also replicates the original gameplay, but stays at a constant speed and colour count of your choosing.
- **Public leaderboard:**  
  Top 10 scores on a global leaderboard for arcade mode, plus your own local leaderboards for both arcade and practice play.
- **Multiple input methods:**  
  On a touch screen, swipe left, right or down to move the falling blocks in the same style as the original game.  
  With a keyboard or controller, the game handles exactly as it does in the original (tested with Xbox and some generic controllers).
  You can also use your TV's remote (tested on Fire TV).
- **Power bar and special abilities:**  
  Also replicates the original gameplay, but with one extra special.  
  Clearing a 2x2 square group charges the power bar. Clear four 2x2 squares to gain a special ability.  
  You can then tap on a special ability icon to trigger it:  
  - Red:	Clear bottom three rows.  
  - Green:	Clear middle three columns.  
  - Blue:	Clear all blocks of a selected colour.  
  - Yellow:	Pause automatic falling for four blocks.  
  - Pink:	Clear the entire board. Needs all three power blocks full, and uses all of them. (thanks for the idea, Marty!)
- **Save and continue:**  
  Leave a game at any point and pick it up again next time.  
- **Sound and vibration:**  
  Music and sound with volume sliders, plus vibration that pulses with each cleared cube.  
  Each of these can be individually toggled at any time via the pause menu.

---

### How to get the game:
If you don't want to (or you can't) install the game on your device, you can play the game online at https://qub3d.tdgalea.co.uk. This works both on desktop and mobile.  
Alternatively, grab your respective installer from the releases section:  
  
- **Android:** Get the APK and install it.  
	If you're here on your Android device, you can download it directly and open it.<br/>
	If you're on a PC, you can use ADB, or send the APK to your phone and use a file manager.<br/>
	If you've never installed an APK manually before, Android will ask you to allow installs from whatever app you open it from. This does not happen with ADB.
  
- **Linux:** Get the Linux ZIP, unzip it anywhere, and run QUB3D.x86_64

- **Mac:** Get the mac ZIP, unzip it anywhere and run QUB3D.app (move to your Applications folder to find in Spotlight/Applications).
	The app isn't notarised by Apple, so for the first time, right-click it and choose Open (or allow it under System Settings &gt; Privacy &amp; Security).
  
- **Windows:** Get the Windows ZIP, unzip it anywhere and run QUB3D.exe
	SmartScreen may warn about an unrecognised app: choose More info, then Run anyway.

---

### Credits
- Built upon [adibakshi28's QUB3D-Android](https://github.com/adibakshi28/QUB3D-Android).
- All code and icons after forking from adibakshi28 are generated by Claude, with thorough testing after.
- Font: [High School USA Sans by AbdulMakesFonts](https://www.fontspace.com/high-school-usa-font-f16127) (freeware).

---

<h3>License</h3>
	<p>This project is licensed under the MIT License. See the LICENSE file for more information.</p>
</h3>
