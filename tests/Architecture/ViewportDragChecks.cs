using CommunityToolkit.Mvvm.Messaging;
using Structural.Core.Diagnostics;
using Structural.Hosts.Viewport;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Xunit;

namespace Architecture;

public sealed class ViewportDragChecks
{
    [Fact]
    public void WindowReplacesAndCrossingAddsOnlyIntersectedObjects()
    {
        var camera = new ViewportViewModel();
        double angle = camera.Angle;
        var selection = new SelectionService(new WeakReferenceMessenger());
        var old = ObjectId.New();
        var joint = ObjectId.New();
        var beam = ObjectId.New();
        var slab = ObjectId.New();
        (ObjectId, Geometry)[] hits =
        [
            (joint, new EllipseGeometry(new(5, 5), 1, 1)),
            (beam, new LineGeometry(new(-5, 5), new(15, 5))),
            (slab, new RectangleGeometry(new Rect(8, 8, 6, 6))),
            (ObjectId.New(), new LineGeometry(new(9, 20), new(20, 9)))
        ];
        selection.Set([old]);
        var right = new ViewportDrag(new(0, 0), MouseButton.Left, ModifierKeys.None, true);
        right.Move(new(10, 10), camera);
        right.Select(selection, hits);
        Assert.Equal(joint, Assert.Single(selection.Ids));
        var left = new ViewportDrag(new(10, 0), MouseButton.Left, ModifierKeys.None, true);
        left.Move(new(0, 10), camera);
        left.Select(selection, hits);
        Assert.Equal([joint, beam, slab], selection.Ids.ToArray());
        selection.Set([old]);
        var add = new ViewportDrag(new(10, 10), MouseButton.Left, ModifierKeys.Control, true);
        add.Move(default, camera);
        add.Select(selection, hits);
        Assert.Equal([old, joint, beam, slab], selection.Ids.ToArray());
        Assert.Equal(angle, camera.Angle);
        Assert.Equal(default, camera.Pan);
        right.Select(selection, []);
        Assert.Empty(selection.Ids);
    }

    [Fact]
    public void CameraAndDrawingGesturesDoNotSelect()
    {
        var camera = new ViewportViewModel();
        var pan = new ViewportDrag(default, MouseButton.Left, ModifierKeys.Shift, true);
        pan.Move(new(2, 1), camera);
        Assert.False(pan.Moved);
        pan.Move(new(10, 20), camera);
        Assert.Equal(new Vector(10, 20), camera.Pan);
        var orbit = new ViewportDrag(default, MouseButton.Middle, ModifierKeys.None, true);
        double angle = camera.Angle;
        orbit.Move(new(10, 20), camera);
        Assert.NotEqual(angle, camera.Angle);
        Assert.False(new ViewportDrag(default, MouseButton.Left, ModifierKeys.Control, false).IsWindow);
    }
}
