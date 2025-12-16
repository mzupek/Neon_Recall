# Quick Fix: HUD Text Fields Not Showing

## The Problem

The TextMeshPro fields (`Depth Text TMP`, `Streak Text TMP`, `Score Text TMP`) are wrapped in conditional compilation (`#if TMP_PRESENT || UNITY_TEXTMESHPRO`). If these define symbols aren't set, the fields won't appear in the Inspector.

## Solution 1: Add Scripting Define Symbol (If Using TextMeshPro)

If you're using **TextMeshPro** components:

1. **Edit** → **Project Settings** → **Player**
2. **Other Settings** → Scroll to **Scripting Define Symbols**
3. **Platform**: Make sure **iOS** is selected (or **Any Platform**)
4. **Add** `TMP_PRESENT`:
   - Click the **+** button
   - Type: `TMP_PRESENT`
   - Press Enter
5. **Apply** and let Unity recompile

After recompiling, the TMP fields should appear in HUDController Inspector.

---

## Solution 2: Use Regular Unity UI Text (Simpler)

If you're using **regular Unity UI Text** components (not TextMeshPro):

1. **Select your HUD text GameObjects** (Depth, Streak, Score)
2. **Check** - do they have:
   - ✅ **Text** component (UnityEngine.UI.Text) → Use Solution 2A
   - ✅ **TextMeshPro - Text (UI)** component → Use Solution 1 above

### Solution 2A: Drag Text Components

1. **Select HUDController** GameObject
2. **In Inspector**, drag your Text components into:
   - **Depth Text** → drag Depth Text GameObject
   - **Streak Text** → drag Streak Text GameObject  
   - **Score Text** → drag Score Text GameObject
3. **Leave TMP fields empty** (they won't show if TMP isn't installed/defined)

---

## Solution 3: Check TextMeshPro Installation

If you want to use TextMeshPro but fields don't appear:

1. **Window** → **Package Manager**
2. **Search** for "TextMeshPro"
3. **Check** if it shows as **Installed**
4. If not installed:
   - Click **Install**
   - Unity will prompt to import TMP Essentials - click **Import**
5. **Restart Unity** or let it recompile
6. **Add** `TMP_PRESENT` to Scripting Define Symbols (Solution 1)

---

## Which Solution Should You Use?

**Check your HUD text GameObjects:**
- If they have **Text** component → Use **Solution 2A** (drag Text components)
- If they have **TextMeshPro** component → Use **Solution 1** (add define symbol)

---

## Quick Test

After applying the fix:

1. **Select HUDController** in Hierarchy
2. **Check Inspector**:
   - If using Text: `Depth Text`, `Streak Text`, `Score Text` fields should accept drag-and-drop
   - If using TMP: `Depth Text TMP`, `Streak Text TMP`, `Score Text TMP` fields should appear
3. **Drag your text components** into the appropriate fields
4. **Press Play** and check Console for HUDController logs

---

## Note for iOS Build

When building for iOS, make sure the Scripting Define Symbols are set for **iOS** platform specifically, not just "Any Platform". Unity sometimes doesn't carry over defines between platforms.

