# Quick Fix: Start Button & HUD TextMeshPro Support

## ✅ Fixed Both Issues

### 1. Start Button Not Hiding ✅
Created `StartButtonController.cs` - automatically hides/shows button based on run state.

### 2. HUD TextMeshPro Support ✅
Updated `HUDController.cs` - now supports both Unity UI Text AND TextMeshPro.

---

## Setup Instructions

### Fix 1: Start Button Hiding

**Steps**:
1. **Select your Start Button GameObject** in Hierarchy
2. **Add Component** → `StartButtonController` (search for it)
3. **Wire the reference**:
   - **Start Button** field → drag the Start Button GameObject itself (or leave empty, it will find itself)
4. **Done!** Button will now hide when run starts, show when run ends.

**How it works**:
- Listens to `EventBus.OnRunStarted` → hides button
- Listens to `EventBus.OnRunCompleted` → shows button
- Listens to `EventBus.OnRunFailed` → shows button

---

### Fix 2: HUD TextMeshPro Support

**Steps**:
1. **Select HUDController GameObject** in Hierarchy
2. **In Inspector**, you'll now see **TWO sets of fields**:
   - **Old fields** (for Unity UI Text):
     - Depth Text
     - Streak Text
     - Score Text
   - **New fields** (for TextMeshPro):
     - Depth Text TMP
     - Streak Text TMP
     - Score Text TMP

3. **Drag your TextMeshPro components** into the **TMP fields**:
   - Depth Text TMP → drag your depth TextMeshPro component
   - Streak Text TMP → drag your streak TextMeshPro component
   - Score Text TMP → drag your score TextMeshPro component

4. **Leave the old Text fields empty** (or remove them if you're only using TMP)

**How it works**:
- HUDController checks both Text and TMP components
- Updates whichever one is assigned
- You can use either Text OR TMP (or both, but that's redundant)

---

## Quick Checklist

- [ ] StartButtonController added to Start Button GameObject
- [ ] HUDController → Depth Text TMP field assigned
- [ ] HUDController → Streak Text TMP field assigned
- [ ] HUDController → Score Text TMP field assigned

---

## Testing

1. **Press Play**
2. **Click Easy Mode button**
3. **Expected**:
   - ✅ Start button disappears
   - ✅ HUD shows depth/streak/score (if TextMeshPro components are assigned)

---

## Troubleshooting

### Start Button Still Visible?
- Check Console for errors
- Verify StartButtonController is on the Start Button GameObject
- Verify the Start Button GameObject is assigned (or leave empty for auto-detect)

### HUD Not Showing?
- Check HUDController → TextMeshPro fields are assigned
- Check Console for HUDController initialization logs
- Verify CanvasGroup exists and alpha > 0
- Check TextMeshPro components are enabled and visible

### TextMeshPro Fields Not Appearing?
- Make sure Unity has TextMeshPro package installed
- The fields use `#if UNITY_TEXTMESHPRO` - if TMP isn't installed, fields won't show
- Install via: **Window** → **Package Manager** → Search "TextMeshPro" → Install

---

That's it! Both issues should be fixed now.

