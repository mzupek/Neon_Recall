# Quick Fix: NullReferenceException in RunController

## ✅ Fixed

The error was in `RunController.Reset()` trying to access `_activeProfile` before it was initialized.

**Fixed**: Added null checks so Reset() works even when called before Initialize().

---

## About the ScriptableObjects Folder

The folder `Assets/ScriptableObjects/` doesn't exist yet - **that's fine!** You need to create it.

### Step-by-Step: Create the Folder Structure

1. **In Unity Project Window**:
   - Right-click on `Assets` folder
   - Select **Create** → **Folder**
   - Name it: **`ScriptableObjects`**

2. **Create Subfolders**:
   - Right-click `ScriptableObjects` → **Create** → **Folder** → Name: **`DifficultyProfiles`**
   - Right-click `ScriptableObjects` → **Create** → **Folder** → Name: **`LevelConfigs`**
   - Right-click `ScriptableObjects` → **Create** → **Folder** → Name: **`ScoringConfigs`**
   - Right-click `ScriptableObjects` → **Create** → **Folder** → Name: **`StreakConfigs`**

### Create the Assets

Once folders exist:

1. **Navigate to** `Assets/ScriptableObjects/DifficultyProfiles/`

2. **Right-click** → **Create** → Look for:
   - **"Neon Recall"** → **"Config"** → **"Difficulty Profile"**
   
   **OR** if that menu doesn't appear:
   - Right-click → **Create** → Search for **"Difficulty Profile"**

3. **Name the asset**: `DifficultyProfile_Easy`

4. **Repeat** for Normal and Hard

---

## If Menu Items Don't Appear

If you don't see "Neon Recall" → "Config" → "Difficulty Profile" in the Create menu:

1. **Check Console** for compilation errors
2. **Wait for Unity to finish compiling** (check bottom-right corner)
3. **Try refreshing**: Right-click in Project window → **Refresh**
4. **Alternative**: Search in Create menu for "Difficulty" or "Profile"

The menu path is defined by:
```csharp
[CreateAssetMenu(fileName = "DifficultyProfile", menuName = "Neon Recall/Config/Difficulty Profile")]
```

So it should appear under: **Create** → **Neon Recall** → **Config** → **Difficulty Profile**

---

## Quick Test After Fix

1. **Select RunController** in Hierarchy (or prefab)
2. **Click Reset** button in Inspector (if visible)
3. **Should NOT crash** anymore ✅

The error should be gone now!

