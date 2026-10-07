# Game Balancing Framework (GBF)

The **Game Balancing Framework (GBF)** is an AI-assisted Unity framework for evaluating and balancing gameplay configurations against defined gameplay objectives.

This repository contains the Unity samples used to evaluate the framework and to compare GBF-generated balanced results

## Project Requirements

- **Unity 2023.1.17f1**
- The repository/version supplied for the study

## Study Games

The manual balancing comparison uses five games:

- **Dodgeball**
- **DungeonEscape**
- **Match3**
- **Pyramids**
- **Soccer**

The game folders are located under:

```text
Assets/Scenes/
```

Each game contains its own scene files and balancing configuration.

## Manual Balancing

The project includes a **Manual Balancer** that allows a participant to choose gameplay parameter values and test them against the same configured objectives used for the GBF comparison.

[Watch Demo](Docs/videos/manual-balancing/demo.mp4)

For the manual balancing study, participants:

1. open the relevant game folder;
2. open the scene with **Variance** in its name;
3. open **Game Balancer → Manual Balance**;
4. enter their supplied Participant ID;
5. check the supplied initial parameter values;
6. run one baseline simulation using those starting values;
7. review the result;
8. then begin adjusting values and repeating simulations to manually balance the game.

The basic workflow is:

```text
Open Variance scene
        ↓
Game Balancer → Manual Balance
        ↓
Check supplied initial values
        ↓
Apply Values to Scene
        ↓
Simulate Once
        ↓
Observe and review baseline result
        ↓
Adjust values
        ↓
Apply Values to Scene
        ↓
Simulate Once
        ↓
Review feedback
        ↓
Repeat
```

There is no required number of attempts. A participant may stop once the game reports **Balanced** or when they decide they do not want to continue with further attempts.

### Manual Balancing Instructions

For the full participant workflow, supplied initial-value tables, Manual Balancer UI guide, result interpretation, and troubleshooting, see:

**[Manual Balancing Guide](Docs/ManualBalancingGuide.md)**

## Manual Balancing Result Files

Manual balancing results are written to:

```text
Assets/ManualTesting/
```

The generated CSV files are named using the Unity scene.

For example:

```text
SoccerTwos - Variance_ManualBalanceSessions.csv
SoccerTwos - Variance_ManualBalanceValues.csv
```

> [!WARNING]
> Participant result CSV files must **not** be committed or uploaded to GitHub.

All attempts, including unsuccessful attempts, should be retained and returned to the researcher using the method provided in the participant instructions.

Participant result files should use only the supplied participant code. Do not add names, employer/company information, contact details, or other identifying information.

A `.gitignore` rule can be used to help prevent accidental commits:

```gitignore
# Manual balancing participant results
Assets/ManualTesting/*.csv
Assets/ManualTesting/*.csv.meta
```

## Documentation

- **[Manual Balancing Guide](Docs/ManualBalancingGuide.md)** — participant instructions, starting values, UI controls, results, and troubleshooting.

Additional framework documentation can be added under `Docs/` as the project develops.