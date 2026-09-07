# Manual Balancing Guide

This guide explains how to complete the manual balancing task for the five study games.

The main workflow is:

> **Open Variance scene → run the supplied starting values once → review the result → change values → Apply Values to Scene → Simulate Once → repeat**

You may observe the game while each simulation is running.

> [!IMPORTANT]
> Make your own balancing decisions. The researcher can help with technical problems, but will not tell you which values to choose.

---

## 1. Open the correct game scene

The study uses five games:

- **Dodgeball**
- **DungeonEscape**
- **Match3**
- **Pyramids**
- **Soccer**

They are under:

```text
Assets/Scenes/
```

Each game has its own `Scenes` folder.

![The five game folders in the Unity Project window](images/manual-balancing/01-five-game-folders.png)

### Before opening Manual Balance

1. Open one of the five game folders.
2. Open its `Scenes` folder.
3. Open the scene with **Variance** in its name.
4. Wait for the scene to load.
5. Then open:

```text
Game Balancer → Manual Balance
```

![Opening Game Balancer → Manual Balance](images/manual-balancing/00-open-manual-balance.png)

> [!IMPORTANT]
> Always open the **Variance** scene first. The Manual Balancer uses the configuration and environments from the currently open scene.

![Full Manual Balance window](images/manual-balancing/02-manual-balance-window.png)

---

# 2. First run: use the supplied starting values

The **first simulation for each game is the baseline**.

Before changing anything:

1. Enter your supplied **Participant ID** (`P1`–`P5`).
2. Check the values in **Values to Balance** against the table for that game below.
3. If any value is different, enter the listed **Initial Value**.
4. Click **Apply Values to Scene**.
5. Click **Simulate Once** immediately afterwards.
6. Observe the game while it runs if useful.
7. Review the result when the simulation finishes.
8. **Only after this baseline run should you start changing values.**

![Participant ID and Values to Balance](images/manual-balancing/03-participant-and-values.png)

## DungeonEscape

| Parameter | Min | Max | Initial Value |
| --- | ---: | ---: | ---: |
| Number of active dragons | 1 | 3 | **1** |
| Number of active players | 2 | 5 | **3** |
| Player run speed | 1 | 15 | **5** |
| Player rotation speed | 1 | 30 | **15** |
| Dragon run speed | 1 | 10 | **3** |
| Dragon rotation speed | 1 | 30 | **10** |

## Pyramids

| Parameter | Min | Max | Initial Value |
| --- | ---: | ---: | ---: |
| Player speed | 1 | 10 | **2** |
| Player rotation speed | 50 | 200 | **200** |
| Obstacles in Area 1 | 0 | 3 | **1** |
| Obstacles in Area 2 | 0 | 3 | **1** |
| Obstacles in Area 3 | 0 | 3 | **1** |
| Obstacles in Area 4 | 0 | 3 | **1** |
| Obstacles in Area 5 | 0 | 3 | **1** |
| Obstacles in Area 6 | 0 | 3 | **1** |

## Soccer

| Parameter | Min | Max | Initial Value |
| --- | ---: | ---: | ---: |
| Striker lateral speed | 0.1 | 3 | **0.3** |
| Striker forward speed | 0.1 | 3 | **1.3** |
| Goalie lateral speed | 0.1 | 3 | **1.0** |
| Goalie forward speed | 0.1 | 3 | **1.0** |
| Kick power force | 0.1 | 2 | **1** |

## Match3

| Parameter | Min | Max | Initial Value |
| --- | ---: | ---: | ---: |
| Board rows | 6 | 9 | **9** |
| Board columns | 6 | 8 | **8** |
| Basic cell points | 1 | 2 | **1** |
| Special cell 1 points | 2 | 3 | **2** |
| Special cell 2 points | 2 | 4 | **3** |

## Dodgeball

| Parameter | Min | Max | Initial Value |
| --- | ---: | ---: | ---: |
| Ball spawn radius | 2 | 6 | **3** |
| Number of balls to spawn | 2 | 10 | **7** |
| Player max hit points | 3 | 7 | **5** |
| Max balls to pick up | 2 | 4 | **4** |
| Player run speed | 5 | 15 | **5** |
| Shooting rate | 0.02 | 0.05 | **0.02** |
| Throw force | 1 | 5 | **2** |

---

# 3. Balancing the game

After the baseline result, choose what you want to change.

For every new attempt:

1. Change one or more values under **Values to Balance**.
2. Click **Apply Values to Scene**.
3. Click **Simulate Once**.
4. Wait for the simulation to finish.
5. Review the result.
6. Compare it with **Previous Attempts**.
7. Decide what you want to try next.

Repeat until:

- the game reports **Balanced**, or
- you decide you do not want to make any more attempts.

There is **no required number of attempts**, and you are **not required to achieve Balanced**.

![Apply Values to Scene, Simulate Once, and Restart Manual Process](images/manual-balancing/04-apply-and-simulate.png)

---

# 4. What the Manual Balance controls do

| Control | What it does |
| --- | --- |
| **Refresh** | Re-checks the current scene and balancing setup. |
| **Reload Defaults** | Reloads the configured starting/default parameter values. |
| **Reload From Scene** | Reads the values currently applied in the scene. |
| **Participant ID** | Your supplied participant code (`P1`–`P5`). |
| **Value / slider** | The parameter value you want to test. Values stay inside the displayed Allowed range. |
| **Apply Values to Scene** | Applies the values currently shown in the Manual Balancer to the game. |
| **Simulate Once** | Runs one simulation using those values and records the result. |
| **Restart Manual Process** | Clears the current temporary run state but keeps your Participant ID, entered values, Previous Attempts, and saved CSV data. |
| **Refresh History** | Reloads the Previous Attempts table from the saved result files. |
| **Reapply** | Loads a saved Previous Attempt's parameter values back into Values to Balance and applies them to the current scene. |

> [!IMPORTANT]
> Changing a value is not enough by itself. For every attempt use:
>
> **Apply Values to Scene → Simulate Once**

---

# 5. User-Defined Objectives

The **User-Defined Objectives** section shows what the game is being evaluated against.

| Column | Meaning |
| --- | --- |
| **Objective** | The game value being measured. |
| **Target** | The desired range for that objective. |
| **Valid Range** | The wider range used when scoring how close the result is to the target. |

You do not edit these objectives during the study.

![User-Defined Objectives](images/manual-balancing/05-objectives.png)

---

# 6. Understanding the result

After a simulation finishes, look at **Latest Simulation**.

![Latest Simulation result](images/manual-balancing/06-latest-result.png)

### Result

- **Balanced** — all configured objectives were met.
- **Continue Balancing** — one or more objectives were not fully met.

An unsuccessful attempt is still useful and must be kept.

### Objectives Met

Example:

```text
4/6
```

This means 4 of the 6 configured objectives were met.

### Overall Score

Example:

```text
0.8734
```

The score is displayed to four decimal places.

A higher score means the attempt performed better against the configured objective targets overall.

Use the score together with:

- **Objectives Met**
- the game behaviour you observed
- **Previous Attempts**

Do not rely on the score alone.

---

# 7. Previous Attempts

The **Previous Attempts** table lets you compare earlier runs.

It shows:

- attempt number
- Participant ID
- values used
- objectives met
- score
- whether the attempt passed
- completion time

Use it to see which changes improved or reduced the result.

### Reapply a previous attempt

Each saved attempt has a **Reapply** button.

Click **Reapply** to load that attempt's saved parameter values back into **Values to Balance** and apply them to the current scene.

This does **not** create a new attempt by itself. After checking the restored values, click **Simulate Once** if you want to run that parameter combination again. The new simulation will be saved as a new attempt.

Do **not** delete unsuccessful attempts.

![Previous Attempts and Reapply button](images/manual-balancing/07-previous-attempts.png)

---

# 8. If you need to restart the current process

Use **Restart Manual Process** if the current manual run state needs to be cleared.

Restart keeps:

- your Participant ID
- your current parameter values
- Previous Attempts
- saved CSV history

It does **not** mean "return to the initial values."

If you actually want to restore the configured starting values, use **Reload Defaults** instead.

---

# 9. Result files

Manual balancing results are saved under:

```text
Assets/ManualTesting/
```

The files are named after the scene, for example:

```text
SoccerTwos - Variance_ManualBalanceSessions.csv
SoccerTwos - Variance_ManualBalanceValues.csv
```

Keep the generated files from **all attempts**, including unsuccessful attempts.

![Manual balancing CSV result files](images/manual-balancing/08-manual-testing-csvs.png)

> [!WARNING]
> Do **not** commit or upload participant result CSV files to GitHub.

When you have finished the five games, return the generated CSV result files to the researcher by email.

Do not add your name, employer/company name, contact details, or other identifying information to the CSV files.

---

# 10. Quick troubleshooting

### Manual Balance shows the wrong game or configuration

Close it, open the correct **Variance** scene, then open:

```text
Game Balancer → Manual Balance
```

### No objectives are shown

Do not continue the run. Check that the correct Variance scene is open. If the problem remains, contact the researcher for technical help.

### A CSV is locked / in use

Close the CSV in Excel or another application and try **Refresh History** again.

### The simulation does not finish

If it appears to be a technical problem, use **Restart Manual Process** or contact the researcher.

---

# Quick workflow

```text
Open game's Variance scene
        ↓
Game Balancer → Manual Balance
        ↓
Enter Participant ID
        ↓
Check/enter the supplied Initial Values
        ↓
Apply Values to Scene
        ↓
Simulate Once
        ↓
Observe + review BASELINE result
        ↓
Change values yourself
        ↓
Apply Values to Scene
        ↓
Simulate Once
        ↓
Review Latest Simulation + Previous Attempts
        ↓
Repeat until Balanced or you choose to stop
        ↓
Return CSV files to researcher
```
