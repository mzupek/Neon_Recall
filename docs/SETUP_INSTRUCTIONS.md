# Unity Setup Instructions

## Required Unity Packages

After importing the project, you need to install the following packages via **Window > Package Manager**:

### 1. Unity UI (com.unity.ugui)
**This is required for all UI components!**

1. Open **Window > Package Manager**
2. Click the **+** button (top left)
3. Select **Add package by name...**
4. Enter: `com.unity.ugui`
5. Click **Add**

Alternatively:
- In Package Manager, switch to **Unity Registry** (top left dropdown)
- Search for "UI"
- Find **Unity UI (com.unity.ugui)** and click **Install**

### 2. Input System (com.unity.inputsystem) - Optional but Recommended
1. Open **Window > Package Manager**
2. Click the **+** button
3. Select **Add package by name...**
4. Enter: `com.unity.inputsystem`
5. Click **Add**

**Note**: The code will work without Input System (uses legacy Input as fallback), but Input System is recommended for better mobile touch support.

### 3. TextMeshPro (com.unity.textmeshpro) - Optional
If you want to use TextMeshPro instead of Unity UI Text:
1. Open **Window > Package Manager**
2. Click the **+** button
3. Select **Add package by name...**
4. Enter: `com.unity.textmeshpro`
5. Click **Add**

## After Installing Packages

1. **Restart Unity** or let it recompile
2. All compilation errors should be resolved
3. If errors persist, check **Edit > Project Settings > Player > Other Settings > Scripting Define Symbols** and ensure no conflicting defines

## Unity 6 Specific Notes

- Unity 6.3 LTS is fully supported
- All code is compatible with Unity 6
- If you see any deprecation warnings, they're minor and can be addressed later

## Verification

After installing packages, you should see:
- ✅ No compilation errors in Console
- ✅ All scripts compile successfully
- ✅ UI components are available in Component menu

