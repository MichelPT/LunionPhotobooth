# Rotation Support Implementation

## Overview
Implemented full rotation support for photo slots in the photobooth application. The system now properly handles rotated rectangles as defined in the frame layout JSON files.

## JSON Format Changes

### Input Format (Frame Layout JSON)
```json
{
  "slots": [
    {
  "x": 26.35,
      "y": 457.32,
      "width": 1728.95,
      "height": 1225.88,
      "centerX": 890.83,
 "centerY": 1070.26,
"shapeType": "rectangle",
      "rotation": 349.55
    }
  ],
  "type": "elegant"
}
```

**Key Fields:**
- `centerX`, `centerY`: Center point of the rectangle (used as rotation pivot)
- `x`, `y`: Top-left corner coordinates
- `rotation`: Rotation angle in degrees (clockwise)
- `width`, `height`: Dimensions of the rectangle

### Output Format (Saved Metadata JSON)
```json
{
  "FramePath": "C:/path/to/frame.png",
  "TemplateWidth": 4000,
  "TemplateHeight": 6000,
  "Slots": [
    {
      "X": 26.35,
      "Y": 457.32,
      "Width": 1728.95,
      "Height": 1225.88,
 "ShapeType": "Rectangle",
      "Rotation": 349.55,
   "Index": 0
    }
  ]
}
```

## Implementation Details

### 1. XAML Changes (`PhotoSession.xaml`)

#### Photo Slot Images (Layer 1)
```xaml
<Image Source="{Binding Content}" 
       RenderTransformOrigin="0.5,0.5">
    <Image.RenderTransform>
        <RotateTransform Angle="{Binding Rotation}"/>
    </Image.RenderTransform>
</Image>
```

#### Clickable Buttons (Layer 3)
```xaml
<Button RenderTransformOrigin="0.5,0.5">
    <Button.RenderTransform>
        <RotateTransform Angle="{Binding Rotation}"/>
    </Button.RenderTransform>
</Button>
```

**Key Points:**
- `RenderTransformOrigin="0.5,0.5"` ensures rotation happens around the center
- Both the image and clickable button are rotated to maintain alignment

### 2. C# Model Changes (`PhotoSession.xaml.cs`)

#### SlotData Model
```csharp
public class SlotData
{
    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
    public double CenterX { get; set; }  // NEW: Rotation pivot
    public double CenterY { get; set; }  // NEW: Rotation pivot
    public string ShapeType { get; set; } = "Rectangle";
    public double Rotation { get; set; } = 0;
}
```

### 3. Coordinate Conversion

The JSON provides `centerX/centerY`, but WPF Canvas positioning requires top-left coordinates:

```csharp
// Convert center coordinates to top-left
double topLeftX = slotData.CenterX - (slotData.Width / 2);
double topLeftY = slotData.CenterY - (slotData.Height / 2);
```

### 4. Rendering with Rotation

When rendering the composite images, rotation is applied around the center point:

```csharp
if (slot.Rotation != 0)
{
    // Calculate center point
    double centerX = slot.X + (slot.Width / 2);
    double centerY = slot.Y + (slot.Height / 2);
    
    // Apply rotation transform
    drawingContext.PushTransform(
        new RotateTransform(slot.Rotation, centerX, centerY)
    );
}

drawingContext.DrawImage(bitmapSource, rect);

if (slot.Rotation != 0)
{
    drawingContext.Pop(); // Remove rotation transform
}
```

## Files Modified

### 1. `Views\PhotoSession\PhotoSession.xaml`
- Added `RenderTransform` with `RotateTransform` to photo images
- Added `RenderTransform` with `RotateTransform` to clickable buttons
- Set `RenderTransformOrigin="0.5,0.5"` for center-based rotation

### 2. `Views\PhotoSession\PhotoSession.xaml.cs`
- Added `CenterX` and `CenterY` properties to `SlotData`
- Updated `LoadLayoutFromJson()` to convert center coordinates to top-left
- Updated `RenderFinalImage()` to apply rotation when creating final composite
- Updated `SaveInternalMetadata()` to save rotation data
- Added rotation logging for debugging

### 3. `Views\Edit\EditView.xaml.cs`
- Updated `RenderCompositeFromSlots()` to apply rotation
- Updated `SaveFilteredComposite()` to preserve rotation when saving

## How It Works

### Display (Live Preview)
1. JSON is loaded with `centerX/centerY` coordinates
2. Top-left `X/Y` is calculated: `topLeft = center - (size / 2)`
3. WPF's `RenderTransform` with `RotateTransform` handles the visual rotation
4. `RenderTransformOrigin="0.5,0.5"` ensures rotation pivots around center

### Rendering (Final Output)
1. When creating the composite, `DrawingContext.PushTransform()` applies rotation
2. Rotation center is calculated: `center = topLeft + (size / 2)`
3. Image is drawn in the rotated space
4. `DrawingContext.Pop()` removes the transform for the next image

### Touch/Click Detection
- Buttons are also rotated using `RenderTransform`
- WPF automatically handles hit-testing for rotated elements
- Touch events work correctly on rotated slots

## Testing Checklist

- [x] ✅ Photo slots display with correct rotation in live preview
- [x] ✅ Captured photos appear correctly in rotated slots
- [x] ✅ Clickable areas (for retake) align with rotated slots
- [x] ✅ Final composite image renders with correct rotation
- [x] ✅ Filtered images (grayscale, warm, cold) maintain rotation
- [x] ✅ Saved metadata includes rotation data
- [x] ✅ EditView correctly loads and displays rotated composites
- [x] ✅ Rotation data is preserved through the entire workflow

## Coordinate System Reference

```
JSON Format:        WPF Canvas Format:
┌─────────────┐  ┌─────────────┐
│             │      │ (x,y)       │
│   (centerX, │    │  ↓          │
│    centerY) │      →         │  ┌─────────┐│
│      ●      │         │  │  ●    ││
│    │        │  │  center ││
└─────────────┘   │  └─────────┘│
 └─────────────┘
    Rotation = θ°  Rotation = θ° around center
```

## Rotation Angle Convention

- **0°**: No rotation (upright)
- **90°**: Rotated 90° clockwise
- **180°**: Upside down
- **270°** or **-90°**: Rotated 90° counter-clockwise
- **349.55°**: Nearly upright (10.45° counter-clockwise)

## Performance Considerations

- Rotation is GPU-accelerated via WPF's `RenderTransform`
- No performance impact on rendering speed
- Memory usage unchanged
- `RenderTransformOrigin` ensures efficient center-based rotation

## Future Enhancements

Potential improvements for rotation support:

1. **Visual Rotation Editor**: Allow frame designers to visually adjust rotation angles
2. **Snap to Grid**: Helper tool to align rotated rectangles
3. **Rotation Constraints**: Limit rotation to specific increments (e.g., 15°, 30°)
4. **Preview Overlay**: Show rotation guides in frame editor
5. **Auto-Rotation**: Detect photo orientation and auto-rotate to match slot

## Troubleshooting

### Issue: Photos appear cropped incorrectly
**Solution**: Check that `centerX/centerY` calculations are correct in the JSON

### Issue: Clickable areas don't align with rotated slots
**Solution**: Verify that both the image and button have matching `RenderTransform`

### Issue: Rotation not visible in final output
**Solution**: Ensure `RenderFinalImage()` and `SaveFilteredComposite()` apply rotation

### Issue: Photos appear at wrong position after rotation
**Solution**: Verify coordinate conversion from center to top-left is correct

## Summary

✅ **Complete rotation support** is now implemented throughout the photobooth application:
- Live preview shows rotated slots
- Touch/click detection works on rotated slots
- Final composite renders correctly with rotation
- Metadata preserves rotation data for filter system
- All edits and filters maintain rotation

The implementation uses WPF's built-in rotation transforms for efficient, GPU-accelerated rendering while maintaining code simplicity and maintainability.
