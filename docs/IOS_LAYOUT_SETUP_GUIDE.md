# iOS Layout Setup Guide

This guide will help you fix layout issues when building for iOS devices. iOS devices have various screen sizes, aspect ratios, and safe areas (notches, home indicators) that need to be handled.

## Common iOS Layout Issues

1. **Safe Areas**: Notches and home indicators can overlap UI elements
2. **Different Resolutions**: iPhone models have various screen sizes and pixel densities
3. **Aspect Ratios**: Different iPhone models have different aspect ratios
4. **Canvas Scaling**: UI elements may appear too small or too large on different devices

## Solution Overview

The code has been updated to:
- ✅ Use scalable offsets (percentage-based) instead of fixed pixels
- ✅ Account for iOS safe areas in HUD positioning
- ✅ Use Screen dimensions directly for more accurate calculations
- ✅ Provide SafeAreaHandler component for custom UI elements

## Step 1: Configure Canvas for iOS

### For HUD Canvas (UI Elements)

1. **Select your HUD Canvas** in the Hierarchy
2. **In Canvas component**:
   - **Render Mode**: `Screen Space - Overlay` or `Screen Space - Camera`
   - **Pixel Perfect**: ✅ (checked) - for crisp text on iOS
   - **Sort Order**: Higher number = renders on top

3. **In Canvas Scaler component**:
   - **UI Scale Mode**: `Scale With Screen Size` ⚠️ **IMPORTANT**
   - **Reference Resolution**: `1920 × 1080` (or your target resolution)
   - **Screen Match Mode**: `Match Width Or Height`
   - **Match**: `0.5` (balances width and height)
   - **Reference Pixels Per Unit**: `100`

### For Background Canvas

1. **Select your Background Canvas** in the Hierarchy
2. **In Canvas component**:
   - **Render Mode**: `Screen Space - Camera`
   - **Render Camera**: Assign your Main Camera
   - **Sort Order**: `-50` (renders behind game board)

3. **In Canvas Scaler component**:
   - **UI Scale Mode**: `Scale With Screen Size`
   - **Reference Resolution**: `1920 × 1080`
   - **Screen Match Mode**: `Match Width Or Height`
   - **Match**: `0.5`

## Step 2: Verify HUD Positioning

The `HUDController` now automatically:
- Uses percentage-based offsets (2.5% of screen width/height)
- Accounts for iOS safe areas (notches, home indicators)
- Positions elements at screen corners with proper spacing

**No manual setup needed** - this happens automatically when the game starts.

## Step 3: Add SafeAreaHandler to Custom UI (Optional)

If you have custom UI elements that need safe area handling:

1. **Select the UI GameObject** (e.g., a panel or button)
2. **Add Component** → Search for `SafeAreaHandler`
3. **Configure Safe Area Settings**:
   - **Apply Top Safe Area**: ✅ (for elements near top/notch)
   - **Apply Bottom Safe Area**: ✅ (for elements near bottom/home indicator)
   - **Apply Left/Right Safe Area**: Usually ❌ (unless needed)
   - **Additional Padding**: Add extra spacing if needed

### Example: Menu Button at Bottom

1. Add `SafeAreaHandler` to your menu button
2. Check **Apply Bottom Safe Area**
3. Set **Bottom Padding** to `20` (or desired spacing)
4. The button will automatically move up to avoid the home indicator

## Step 4: Test Different iOS Devices

### In Unity Editor

1. **Game View** → **Aspect Ratio** dropdown
2. Select iOS device presets:
   - `iPhone 14 Pro Max` (6.7" - 1290×2796)
   - `iPhone 14 Pro` (6.1" - 1179×2556)
   - `iPhone SE` (4.7" - 750×1334)
   - `iPad Pro 12.9"` (2732×2048)

3. **Check**:
   - HUD elements are visible and not cut off
   - Board is centered and fills screen appropriately
   - Safe areas are respected (no overlap with notches)

### On Device

1. **Build and Run** on an iOS device
2. **Test on different devices** if possible:
   - iPhone with notch (iPhone X and newer)
   - iPhone without notch (iPhone 8 and older)
   - iPad (different aspect ratio)

## Step 5: Board Scaling

The `BoardSpawner` now:
- Uses `Screen.width` and `Screen.height` directly for accurate calculations
- Calculates tile sizes based on actual screen dimensions
- Adjusts camera orthographic size to fit the board

**No manual configuration needed** - this happens automatically when the board spawns.

## Troubleshooting

### HUD Elements Are Cut Off

**Problem**: HUD text is hidden behind notch or home indicator.

**Solution**:
1. Check that `HUDController.PositionHUDAtCorners()` is being called
2. Verify Canvas Scaler is set to `Scale With Screen Size`
3. Check logs for safe area insets (should show non-zero values on devices with notches)

### Board Too Small or Too Large

**Problem**: Game board doesn't fill screen correctly on iOS.

**Solution**:
1. Check `BoardSpawner` settings:
   - `Fill Screen`: ✅ (checked)
   - `Screen Padding Percent`: `0.05` (5% padding)
   - `Spacing Percent`: `0.03` (3% spacing between tiles)
2. Check camera orthographic size in logs
3. Verify `UpdateCameraToFitBoard()` is being called

### UI Elements Don't Scale

**Problem**: UI buttons/text are too small or too large on iOS.

**Solution**:
1. **Canvas Scaler** → **UI Scale Mode**: Must be `Scale With Screen Size` (not `Constant Pixel Size`)
2. **Reference Resolution**: Set to your target resolution (e.g., `1920×1080`)
3. **Match**: `0.5` (balances width and height scaling)

### Safe Areas Not Working

**Problem**: UI overlaps with notch or home indicator.

**Solution**:
1. Check `Screen.safeArea` in logs (should show non-zero insets on devices with notches)
2. Verify `HUDController.PositionHUDAtCorners()` accounts for safe areas
3. Add `SafeAreaHandler` component to problematic UI elements
4. Ensure Canvas is set to `Screen Space - Overlay` or `Screen Space - Camera`

## Code Changes Summary

### HUDController.cs
- ✅ Uses percentage-based offsets (2.5% of screen size)
- ✅ Accounts for iOS safe areas automatically
- ✅ Positions elements with safe area insets

### BoardSpawner.cs
- ✅ Uses `Screen.width` and `Screen.height` directly
- ✅ More accurate aspect ratio calculations
- ✅ Better handling of different iOS device resolutions

### SafeAreaHandler.cs (New)
- ✅ Component for custom UI elements that need safe area handling
- ✅ Automatically adjusts RectTransform based on device safe areas
- ✅ Supports additional padding for fine-tuning

## Testing Checklist

- [ ] HUD elements visible on all corners
- [ ] No overlap with notch (top safe area)
- [ ] No overlap with home indicator (bottom safe area)
- [ ] Board fills screen appropriately
- [ ] Tiles are properly sized and spaced
- [ ] UI buttons are properly sized and clickable
- [ ] Works on different iPhone models (if available)
- [ ] Works in both portrait and landscape (if supported)

## Additional Notes

- **Safe Areas**: Only apply on actual iOS devices. Unity Editor may show `Screen.safeArea` as full screen.
- **Canvas Scaling**: `Scale With Screen Size` is essential for iOS. `Constant Pixel Size` will cause issues.
- **Reference Resolution**: Use a common resolution like `1920×1080` or `1334×750` (iPhone 8).
- **Pixel Density**: iOS devices have high pixel densities (Retina displays). Ensure your sprites are high resolution.

## Need More Help?

If you're still experiencing layout issues:
1. Check Unity Console logs for safe area values
2. Test on an actual iOS device (not just simulator)
3. Verify Canvas Scaler settings match this guide
4. Check that all UI elements use RectTransform anchors correctly

