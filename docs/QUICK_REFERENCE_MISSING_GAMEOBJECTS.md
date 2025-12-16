# Quick Reference: Missing GameObjects Checklist

## ✅ Scripts That Exist (No Need to Create)
- ✅ `ScoringSystem.cs` - exists in `Assets/Scripts/Scoring/`
- ✅ `GuidedLevelMode.cs` - exists in `Assets/Scripts/Game/Modes/`
- ✅ `EndlessArcadeMode.cs` - exists in `Assets/Scripts/Game/Modes/`
- ✅ `GameModeController.cs` - exists in `Assets/Scripts/Game/Modes/`
- ✅ `RunController.cs` - exists in `Assets/Scripts/Game/Run/`
- ✅ `HUDController.cs` - exists in `Assets/Scripts/UI/`
- ✅ `PowerUpManager.cs` - exists in `Assets/Scripts/PowerUps/`

## ❌ GameObjects That Need to be Created in Scene

These scripts exist, but you need to **create GameObjects** in your Unity scene and attach the scripts to them.

### 1. ScoringSystem GameObject

**Steps**:
1. Right-click in Hierarchy → Create Empty
2. Name it: **"ScoringSystem"**
3. Select it → Add Component → `ScoringSystem` (search for it)
4. **Drag this GameObject** into GameModeController → Scoring System field

**Location**: Can be anywhere, but recommended under "Systems" folder

---

### 2. GuidedLevelMode GameObject

**Steps**:
1. Right-click in Hierarchy → Create Empty
2. Name it: **"GuidedLevelMode"**
3. Select it → Add Component → `GuidedLevelMode` (search for it)
4. **Drag this GameObject** into GameModeController → Guided Level Mode field

**Location**: Recommended under "Systems" folder

---

### 3. EndlessArcadeMode GameObject

**Steps**:
1. Right-click in Hierarchy → Create Empty
2. Name it: **"EndlessArcadeMode"**
3. Select it → Add Component → `EndlessArcadeMode` (search for it)
4. **Drag this GameObject** into GameModeController → Endless Arcade Mode field

**Location**: Recommended under "Systems" folder

---

### 4. PowerUpManager GameObject

**Steps**:
1. Right-click in Hierarchy → Create Empty
2. Name it: **"PowerUpManager"**
3. Select it → Add Component → `PowerUpManager` (search for it)
4. **Drag this GameObject** into PatternManager → Power Up Manager field (if needed)

**Location**: Recommended under "Systems" folder

---

### 5. HUDController GameObject

**Steps**:
1. Right-click in Hierarchy → Create Empty (or under Canvas)
2. Name it: **"HUDController"**
3. Select it → Add Component → `HUDController` (search for it)
4. **Drag this GameObject** into GameModeController → HUD Controller field

**Location**: Recommended under UI Canvas

---

### 6. RunController Prefab (Special Case)

**Steps**:
1. Right-click in Hierarchy → Create Empty
2. Name it: **"RunController"**
3. Select it → Add Component → `RunController` (search for it)
4. **Drag this GameObject** from Hierarchy into `Assets/Prefabs/` folder (creates prefab)
5. **Delete the GameObject** from Hierarchy (we only need the prefab)
6. **Drag the prefab** into GameModeController → Run Controller Prefab field

**Why Prefab**: RunController is created at runtime, so we need a prefab reference, not a scene GameObject.

---

## Quick Visual Checklist

In your Unity Hierarchy, you should have:

```
Gameplay
├─ Systems
│  ├─ GameModeController ✅ (you have this)
│  ├─ ScoringSystem ❌ CREATE THIS
│  ├─ GuidedLevelMode ❌ CREATE THIS
│  ├─ EndlessArcadeMode ❌ CREATE THIS
│  └─ PowerUpManager ❌ CREATE THIS
│
├─ UI
│  └─ Canvas
│     └─ HUDController ❌ CREATE THIS
│
└─ (other existing objects...)
```

---

## How to Verify Scripts Exist

If you're not sure if a script exists:

1. In Unity, go to **Assets** → **Scripts** folder
2. Use the search bar in Project window
3. Type the script name (e.g., "ScoringSystem")
4. If it appears, the script exists ✅
5. If it doesn't appear, the script is missing ❌

---

## Common Mistake

**Wrong**: Looking for the script in the Inspector and thinking it doesn't exist  
**Right**: The script exists, but the GameObject with that script doesn't exist in the scene yet

**Solution**: Create the GameObject, attach the script, then drag it into the reference field.

---

## After Creating All GameObjects

Once you've created all the GameObjects and attached the scripts:

1. Select **GameModeController** in Hierarchy
2. In Inspector, you should see all fields filled (not "None")
3. If any field still says "None", drag the corresponding GameObject into it

---

## Still Seeing "None"?

If you've created the GameObject and attached the script, but it still shows "None":

1. **Check the script name matches exactly**:
   - `ScoringSystem` (not `ScoringSystemScript`)
   - `GuidedLevelMode` (not `GuidedLevelModeController`)
   - `EndlessArcadeMode` (not `EndlessArcadeModeController`)

2. **Check the namespace**:
   - ScoringSystem is in `NeonRecall.Scoring` namespace
   - GuidedLevelMode is in `NeonRecall.Game.Modes` namespace
   - EndlessArcadeMode is in `NeonRecall.Game.Modes` namespace

3. **Verify the script compiled**:
   - Check Console for any compilation errors
   - Scripts won't appear in Add Component if they have errors

---

## Quick Test

After creating all GameObjects:

1. Select **GameModeController**
2. Check Inspector → System References section
3. All fields should have objects assigned (not "None")
4. If any are "None", drag the corresponding GameObject into that field

That's it! The scripts exist, you just need to create the GameObjects and wire them up.

