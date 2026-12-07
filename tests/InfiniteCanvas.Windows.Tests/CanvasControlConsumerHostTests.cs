using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using InfiniteCanvas.Controls;
using InfiniteCanvas.Core;

namespace InfiniteCanvas.Windows.Tests;

/// <summary>
/// Consumer-host gate for ICW-316. A second host references only the canvas
/// library, implements the Core source interfaces, constructs the control,
/// and publishes a frame through the CanvasFrame boundary. This proves the
/// library is usable outside the app assembly and that the control loads
/// with its own resources (no host-defined brushes required).
/// </summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
public sealed class CanvasControlConsumerHostTests
{
    [Test]
    public void PixelometerProjectsTheDisplayedFrameWhileTheCameraMoves()
    {
        var control = new CanvasControl();
        var window = new Window { Content = control, Width = 310, Height = 250, ShowInTaskbar = false };
        try
        {
            window.Show();
            var viewport = new SpatialBounds(100, 1000, 200, 4000);
            var frame = new CanvasFrame(CreateFrozenRaster(64, 48), [], viewport, 0, CanvasFrameIdentity.Default(1));
            control.PublishFrame(frame);
            window.UpdateLayout();
            var presenter = (FrameworkElement)control.FindName("FramePresenter");
            var host = (FrameworkElement)control.FindName("ViewportHost");
            var local = presenter.TranslatePoint(new Point(presenter.ActualWidth / 4, presenter.ActualHeight / 2), host);

            control.ViewModel.Camera.Pan(-50, -50);
            Assert.That(control.TryProjectDisplayedPoint(local, out var accepted, out var world), Is.True);
            Assert.That(accepted, Is.SameAs(frame));
            Assert.That(world.X, Is.EqualTo(150).Within(1e-8));
            Assert.That(world.Y, Is.EqualTo(3000).Within(1e-8));
            control.ClearFrame();
            Assert.That(control.TryProjectDisplayedPoint(local, out _, out _), Is.False);
        }
        finally { window.Close(); }
    }

    [Test]
    public void AnnotationRankingIsReusedUntilProviderRevisionChanges()
    {
        var providers = new NeutralProviderSet();
        var control = new CanvasControl { ProviderSet = providers };
        ICanvasItem[] items = [new HostItem("mark", new SpatialBounds(10, 10, 2, 2))];
        control.PublishFrame(CreateFrame(items, 1));
        var reads = providers.VisualProvider.PriorityReads;
        Assert.That(reads, Is.Positive);

        control.PublishFrame(CreateFrame(items, 2));
        Assert.That(providers.VisualProvider.PriorityReads, Is.EqualTo(reads));

        providers.VisualProvider.ApplyOptions("updated", null, true);
        control.PublishFrame(CreateFrame(items, 3));
        Assert.That(providers.VisualProvider.PriorityReads, Is.GreaterThan(reads));
    }

    [Test]
    public void ClickPrefersSmallerConcentricBoxAndClearsSelectionWhenAnnotationsAreHidden()
    {
        var large = new HostItem("a-large", new SpatialBounds(20, 20, 60, 60));
        var small = new HostItem("z-small", new SpatialBounds(40, 40, 20, 20));
        var control = new CanvasControl { SceneSource = new HostSceneSource() };
        var host = new Window { Content = control, Width = 310, Height = 250, ShowInTaskbar = false };
        try
        {
            host.Show();
            control.PublishFrame(CreateFrame([large, small], 1));
            host.UpdateLayout();
            var presenter = (FrameworkElement)control.FindName("FramePresenter");
            var viewport = (FrameworkElement)control.FindName("ViewportHost");
            var click = presenter.TranslatePoint(new Point(presenter.ActualWidth / 2, presenter.ActualHeight / 2), viewport);
            control.SelectAtViewportPoint(click);
            Assert.That(control.SelectedItem, Is.SameAs(small));

            var hidden = new CanvasFrame(CreateFrozenRaster(64, 48), [large, small], new SpatialBounds(0, 0, 100, 100),
                2, CanvasFrameIdentity.Default(2), new CanvasLayerPlan([new(CanvasLayerKind.Raster, true, 2)]));
            control.PublishFrame(hidden);
            control.SelectAtViewportPoint(click);
            Assert.That(control.SelectedItem, Is.Null);
        }
        finally { host.Close(); }
    }

    [Test]
    public void FrameLayerChangesIndependentlyToggleRetainedBoxesAndLabels()
    {
        var item = new HostItem("item", new SpatialBounds(25, 30, 40, 40));
        var control = new CanvasControl { ProviderSet = new NeutralProviderSet() };
        CanvasFrame Frame(int revision, bool showBoxes, bool showLabels) => new(
            CreateFrozenRaster(64, 48), [item], new SpatialBounds(0, 0, 100, 100), 1,
            CanvasFrameIdentity.Default(revision), new CanvasLayerPlan([
                new(CanvasLayerKind.Annotations, showBoxes, revision),
                new(CanvasLayerKind.Labels, showLabels, revision)
            ]));

        control.PublishFrame(Frame(1, true, false));
        Assert.That(control.AnnotationLayer!.Children.OfType<Border>().Select(element => element.Child),
            Has.Exactly(1).TypeOf<Rectangle>());
        Assert.That(control.AnnotationLayer.Children.OfType<Border>().Select(element => element.Child),
            Has.None.TypeOf<TextBlock>());
        control.PublishFrame(Frame(2, false, true));
        Assert.That(control.AnnotationLayer.Children.OfType<Border>().Select(element => element.Child),
            Has.None.TypeOf<Rectangle>());
        Assert.That(control.AnnotationLayer.Children.OfType<Border>().Select(element => element.Child),
            Has.Exactly(1).TypeOf<TextBlock>());
        control.PublishFrame(Frame(3, false, false));
        Assert.That(control.AnnotationLayer.Children, Is.Empty);
    }

    [Test]
    public void OverviewClickUsesAcceptedFrameAndRespectsHiddenBoxes()
    {
        var bounds = new SpatialBounds(500, 500, 0.1, 0.1);
        var first = new HostItem("a", bounds);
        var second = new HostItem("b", bounds);
        var control = new CanvasControl { SceneSource = new HostSceneSource { Items = [second, first] } };
        var window = new Window { Content = control, Width = 310, Height = 250, ShowInTaskbar = false };
        try
        {
            window.Show();
            var world = new SpatialBounds(0, 0, 1000, 1000);
            var raster = CreateFrozenRaster(64, 48);
            var sequence = (long)int.MaxValue + 1;
            var visible = new CanvasFrame(raster, [second, first], world, 2, CanvasFrameIdentity.Default(sequence));
            Assert.That(visible.Revision, Is.EqualTo(sequence));
            control.PublishFrame(visible);
            window.UpdateLayout();
            var presenter = (FrameworkElement)control.FindName("FramePresenter");
            var host = (FrameworkElement)control.FindName("ViewportHost");
            var near = presenter.TranslatePoint(new Point(presenter.ActualWidth / 2 + 3, presenter.ActualHeight / 2), host);
            control.ViewModel.Camera.Pan(-100, -50);
            control.SelectAtViewportPoint(near);
            Assert.That(control.SelectedItem, Is.SameAs(first));

            var hidden = new CanvasFrame(raster, [first, second], world, 2, CanvasFrameIdentity.Default(sequence + 1),
                new CanvasLayerPlan([new(CanvasLayerKind.Raster, true, 1)]));
            control.PublishFrame(hidden);
            Assert.That(hidden.LayerPlan.IsVisible(CanvasLayerKind.Annotations), Is.False);
            control.SelectAtViewportPoint(near);
            Assert.That(control.SelectedItem, Is.Null);
        }
        finally { window.Close(); }
    }

    [Test]
    public void RegionEditClickMovesNearestCornerWithoutADrag()
    {
        var control = new CanvasControl();
        var window = new Window { Content = control, Width = 310, Height = 310, ShowInTaskbar = false };
        try
        {
            window.Show();
            window.UpdateLayout();
            control.PublishFrame(CreateFrame([new HostItem("mark", new SpatialBounds(10, 10, 1, 1))], 1));
            var layer = (Canvas)control.FindName("RegionLayer");
            Point At(double x, double y) => new(x * layer.ActualWidth / 100, y * layer.ActualHeight / 100);
            Assert.That(control.BeginRegionDrag(At(20, 20), false), Is.True);
            control.EndRegionDrag(At(60, 60));
            var changes = 0;
            control.RegionChanged += (_, _) => changes++;
            var click = At(75, 70);
            Assert.That(control.BeginRegionDrag(click, true), Is.True);
            control.EndRegionDrag(click);
            var region = control.SelectedRegion!.Value;
            Assert.That(region.X, Is.EqualTo(20).Within(1e-8));
            Assert.That(region.Y, Is.EqualTo(20).Within(1e-8));
            Assert.That(region.Right, Is.EqualTo(75).Within(1e-8));
            Assert.That(region.Bottom, Is.EqualTo(70).Within(1e-8));
            Assert.That(changes, Is.EqualTo(1));
        }
        finally { window.Close(); }
    }

    [Test]
    public void ConsumerHost_ConstructsControlAndPublishesFrame()
    {
        var control = new CanvasControl();
        control.SceneSource = new HostSceneSource();

        var raster = CreateFrozenRaster(64, 48);
        var frame = new CanvasFrame(
            raster,
            [new HostItem("a", new SpatialBounds(0, 0, 10, 10))],
            new SpatialBounds(0, 0, 100, 100),
            visibleItemCount: 1,
            totalItemCount: 3,
            width: 64,
            height: 48,
            revision: 7);

        var published = false;
        control.FramePublished += (_, _) => published = true;

        control.PublishFrame(frame);

        Assert.Multiple(() =>
        {
            Assert.That(published, Is.True, "FramePublished must fire for host overlay composition.");
            Assert.That(control.ViewModel.VisibleItemCount, Is.EqualTo(1));
            Assert.That(control.ViewModel.TotalItemCount, Is.EqualTo(3));
            Assert.That(control.ViewModel.VisibleItems, Has.Count.EqualTo(1));
            Assert.That(control.ViewModel.VisibleItems[0].Id, Is.EqualTo("a"));
        });
    }

    [Test]
    public void ConsumerHost_ComposesNeutralVisualForNonSampleItem()
    {
        var control = new CanvasControl
        {
            ProviderSet = new NeutralProviderSet()
        };

        control.PublishFrame(CreateFrame(new HostItem("neutral", new SpatialBounds(10, 20, 30, 40)), 1));

        var annotationLayer = control.AnnotationLayer;
        Assert.That(annotationLayer, Is.Not.Null);
        Assert.That(annotationLayer!.Children.OfType<Border>(), Has.Some.Matches<Border>(item =>
            item.Tag is HostItem hostItem && hostItem.Id == "neutral"));
    }

    [Test]
    public void ConsumerHost_ProviderRevisionRefreshesRetainedVisualAndCanDisableLayer()
    {
        var providerSet = new NeutralProviderSet();
        var control = new CanvasControl
        {
            ProviderSet = providerSet
        };
        var frame = CreateFrame(new HostItem("neutral", new SpatialBounds(10, 20, 30, 40)), 1);

        control.PublishFrame(frame);
        var annotationLayer = control.AnnotationLayer!;
        var retainedElement = annotationLayer.Children.OfType<Border>()
            .Single(element => element.Tag is HostItem);

        providerSet.VisualProvider.ApplyOptions("updated", tooltip: null, enabled: true);
        control.PublishFrame(frame);

        Assert.Multiple(() =>
        {
            Assert.That(annotationLayer.Children.OfType<Border>().Single(element => element.Tag is HostItem), Is.SameAs(retainedElement));
            Assert.That(retainedElement.ToolTip, Is.Null);
        });

        providerSet.VisualProvider.ApplyOptions("hidden", tooltip: null, enabled: false);
        control.PublishFrame(frame);

        Assert.That(annotationLayer.Children, Is.Empty);
    }

    [Test]
    public void ConsumerHost_SelectedOutlineUsesProjectedBoundsAndMaximumZIndex()
    {
        var selected = new HostItem("selected", new SpatialBounds(10, 20, 30, 40));
        var control = CreateAnnotationControl(selected);
        var frame = CreateFrame([selected], 1);

        control.PublishFrame(frame);
        control.SelectAtViewportPoint(new Point(20, 30));
        control.PublishFrame(frame);

        var selectedVisual = FindAnnotationVisual(control, selected);
        var outline = (Rectangle)selectedVisual.Child!;

        Assert.Multiple(() =>
        {
            Assert.That(selectedVisual.Width, Is.EqualTo(19.2).Within(0.001));
            Assert.That(selectedVisual.Height, Is.EqualTo(19.2).Within(0.001));
            Assert.That(outline.Width, Is.EqualTo(selectedVisual.Width));
            Assert.That(outline.Height, Is.EqualTo(selectedVisual.Height));
            Assert.That(Canvas.GetZIndex(selectedVisual), Is.EqualTo(int.MaxValue));
            var marker = (Rectangle)control.SelectionLayer.Children[0];
            Assert.That(marker.Stroke, Is.EqualTo(Brushes.Red));
            Assert.That(marker.StrokeThickness, Is.EqualTo(4));
            Assert.That(marker.HasAnimatedProperties, Is.True);
        });
    }

    [Test]
    public void ConsumerHost_SelectedVisualIsRetainedAcrossEquivalentFramesAndNearbyReordering()
    {
        var selected = new HostItem("selected", new SpatialBounds(10, 20, 30, 40));
        var nearby = new HostItem("nearby", new SpatialBounds(50, 20, 30, 40));
        var control = CreateAnnotationControl(selected);
        var initialFrame = CreateFrame([selected, nearby], 1);

        control.PublishFrame(initialFrame);
        control.SelectAtViewportPoint(new Point(20, 30));
        control.PublishFrame(initialFrame);
        var selectedVisual = FindAnnotationVisual(control, selected);

        control.PublishFrame(CreateFrame([nearby, selected], 2));
        var annotationLayer = control.AnnotationLayer!;

        Assert.Multiple(() =>
        {
            Assert.That(FindAnnotationVisual(control, selected), Is.SameAs(selectedVisual));
            Assert.That(Canvas.GetZIndex(selectedVisual), Is.EqualTo(int.MaxValue));
            Assert.That(((Shape)control.SelectionLayer.Children[0]).HasAnimatedProperties, Is.True);
            Assert.That(annotationLayer.Children.IndexOf(selectedVisual),
                Is.GreaterThan(annotationLayer.Children.IndexOf(FindAnnotationVisual(control, nearby))));
        });
    }

    [Test]
    public void ConsumerHost_DeselectionAndRemovalClearSelectionAnimation()
    {
        var selected = new HostItem("selected", new SpatialBounds(10, 20, 30, 40));
        var nearby = new HostItem("nearby", new SpatialBounds(50, 20, 30, 40));
        var control = CreateAnnotationControl(selected);
        var frame = CreateFrame([selected, nearby], 1);

        control.PublishFrame(frame);
        control.SelectAtViewportPoint(new Point(20, 30));
        control.PublishFrame(frame);
        var selectedVisual = FindAnnotationVisual(control, selected);
        var outline = (Rectangle)control.SelectionLayer.Children[0];

        control.SelectAtViewportPoint(new Point(90, 90));
        control.PublishFrame(frame);

        Assert.Multiple(() =>
        {
            Assert.That(Canvas.GetZIndex(selectedVisual), Is.EqualTo(0));
            Assert.That(outline.HasAnimatedProperties, Is.False);
            Assert.That(control.SelectionLayer.Children, Is.Empty);
        });

        control.SelectAtViewportPoint(new Point(20, 30));
        control.PublishFrame(frame);
        control.SelectionShape = SelectionOutlineShape.Ellipse;
        control.SelectionThickness = 7;
        control.SelectionColor = Brushes.Cyan;
        control.AnimateSelection = false;
        var ellipse = (Ellipse)control.SelectionLayer.Children[0];
        Assert.That(ellipse.HasAnimatedProperties, Is.False);
        Assert.That(ellipse.StrokeThickness, Is.EqualTo(7));
        Assert.That(ellipse.Stroke, Is.EqualTo(Brushes.Cyan));

        control.PublishFrame(CreateFrame([nearby], 2));
        control.ClearFrame();

        Assert.Multiple(() =>
        {
            Assert.That(control.AnnotationLayer!.Children.OfType<Border>(),
                Has.None.Matches<Border>(element => element.Tag is HostItem item && item.Id == selected.Id));
            Assert.That(outline.HasAnimatedProperties, Is.False);
            Assert.That(control.SelectionLayer.Children, Is.Empty);
        });
    }

    [Test]
    public void ConsumerHost_StaleFrameRevision_IsDiscarded()
    {
        // ICW-329: the canvas discards a frame whose revision is older than
        // the last one displayed. The revision is the host render-request
        // version; an out-of-order publish must never overwrite newer state.
        var control = new CanvasControl();
        control.SceneSource = new HostSceneSource();

        var raster1 = CreateFrozenRaster(64, 48);
        var frame1 = new CanvasFrame(
            raster1,
            [new HostItem("a", new SpatialBounds(0, 0, 10, 10))],
            new SpatialBounds(0, 0, 100, 100),
            visibleItemCount: 1,
            totalItemCount: 3,
            width: 64,
            height: 48,
            revision: 7);

        var raster2 = CreateFrozenRaster(64, 48);
        var frame2 = new CanvasFrame(
            raster2,
            [new HostItem("b", new SpatialBounds(0, 0, 10, 10))],
            new SpatialBounds(0, 0, 100, 100),
            visibleItemCount: 1,
            totalItemCount: 3,
            width: 64,
            height: 48,
            revision: 5);

        var publishedCount = 0;
        control.FramePublished += (_, _) => publishedCount++;

        control.PublishFrame(frame1);
        control.PublishFrame(frame2);

        Assert.Multiple(() =>
        {
            Assert.That(publishedCount, Is.EqualTo(1),
                "An older-revision frame must be discarded and not raise FramePublished.");
            Assert.That(control.ViewModel.VisibleItems, Has.Count.EqualTo(1));
            Assert.That(control.ViewModel.VisibleItems[0].Id, Is.EqualTo("a"),
                "The stale frame must not overwrite the newer frame state.");
        });
    }

    [Test]
    public void ConsumerHost_LayerPreparationFailurePreservesAcceptedFrameAndCleansRegistrations()
    {
        var provider = new NeutralProviderSet();
        var control = new CanvasControl
        {
            SceneSource = new HostSceneSource(),
            ProviderSet = provider
        };
        var acceptedItem = new HostItem("accepted", new SpatialBounds(0, 0, 10, 10));
        var acceptedFrame = CreateFrame(acceptedItem, 1);
        control.PublishFrame(acceptedFrame);
        var acceptedVisual = FindAnnotationVisual(control, acceptedItem);
        var acceptedTooltip = acceptedVisual.ToolTip;
        Assert.That(acceptedTooltip, Is.Not.Null);
        var temporaryVisual = new Border();
        var failedFrame = CreateFrame(new HostItem("failed", new SpatialBounds(20, 20, 10, 10)), 2);
        control.FrameLayersPublishing += (_, _) =>
        {
            control.RegisterItemVisual(temporaryVisual, "temporary");
            control.UnregisterItemVisual(acceptedVisual);
            throw new InvalidOperationException("layer preparation failed");
        };

        Assert.Throws<InvalidOperationException>(() => control.PublishFrame(failedFrame));

        Assert.Multiple(() =>
        {
            Assert.That(control.ViewModel.VisibleItems.Single().Id, Is.EqualTo("accepted"));
            Assert.That(control.ViewModel.VisibleItemCount, Is.EqualTo(1));
            Assert.That(temporaryVisual.ToolTip, Is.Null);
            Assert.That(acceptedVisual.ToolTip, Is.SameAs(acceptedTooltip));
            Assert.That(control.AnnotationLayer!.Children.OfType<Border>(),
                Has.None.SameAs(temporaryVisual));
        });
    }

    [Test]
    public void ThrowingOverlayProviderLeavesPreviouslyAcceptedFrameAndItsIdentityIntact()
    {
        var provider = new NeutralProviderSet();
        var control = new CanvasControl { ProviderSet = provider };
        var accepted = new HostItem("accepted", new SpatialBounds(10, 20, 30, 10));
        control.PublishFrame(CreateFrame(accepted, 1));
        var oldVisual = FindAnnotationVisual(control, accepted);
        var tooltip = oldVisual.ToolTip;
        provider.VisualProvider.ThrowOnVisual = true;
        var rejected = new HostItem("candidate", new SpatialBounds(20, 30, 10, 10));
        Assert.Throws<InvalidOperationException>(() => control.PublishFrame(CreateFrame(rejected, 3)));
        Assert.That(control.ViewModel.VisibleItems.Single(), Is.SameAs(accepted));
        Assert.That(oldVisual.ToolTip, Is.SameAs(tooltip));

        provider.VisualProvider.ThrowOnVisual = false;
        control.PublishFrame(CreateFrame(rejected, 2));
        Assert.That(control.ViewModel.VisibleItems.Single(), Is.SameAs(rejected));
    }

    [Test]
    public void ConsumerHost_StaleSemanticIdentity_IsDiscardedEvenWithNewerRenderSequence()
    {
        var control = new CanvasControl
        {
            SceneSource = new HostSceneSource()
        };
        var currentIdentity = new CanvasFrameIdentity(
            "session-a",
            sceneRevision: 2,
            new CanvasLayerRevisionVector(2, 2, 2, 2, 2),
            displayRevision: 2,
            selectionRevision: 2,
            renderSequence: 7);
        var staleIdentity = new CanvasFrameIdentity(
            "session-a",
            sceneRevision: 1,
            new CanvasLayerRevisionVector(1, 1, 1, 1, 1),
            displayRevision: 1,
            selectionRevision: 1,
            renderSequence: 8);
        var firstFrame = new CanvasFrame(
            CreateFrozenRaster(64, 48),
            [new HostItem("current", new SpatialBounds(0, 0, 10, 10))],
            new SpatialBounds(0, 0, 100, 100),
            visibleItemCount: 1,
            totalItemCount: 1,
            width: 64,
            height: 48,
            revision: 7,
            identity: currentIdentity);
        var staleFrame = new CanvasFrame(
            CreateFrozenRaster(64, 48),
            [new HostItem("stale", new SpatialBounds(0, 0, 10, 10))],
            new SpatialBounds(0, 0, 100, 100),
            visibleItemCount: 1,
            totalItemCount: 1,
            width: 64,
            height: 48,
            revision: 8,
            identity: staleIdentity);

        var publishedCount = 0;
        var layerPublishingCount = 0;
        control.FrameLayersPublishing += (_, _) => layerPublishingCount++;
        control.FramePublished += (_, _) => publishedCount++;
        control.PublishFrame(firstFrame);
        control.PublishFrame(staleFrame);

        Assert.Multiple(() =>
        {
            Assert.That(layerPublishingCount, Is.EqualTo(1));
            Assert.That(publishedCount, Is.EqualTo(1));
            Assert.That(control.ViewModel.VisibleItems[0].Id, Is.EqualTo("current"));
        });
    }

    [Test]
    public void ConsumerHost_AcceptsNewSourceSessionWhenRenderSequenceResets()
    {
        var control = new CanvasControl();
        var firstFrame = CreateFrame(
            new HostItem("old", new SpatialBounds(0, 0, 10, 10)),
            revision: 7,
            identity: new CanvasFrameIdentity(
                "session-a",
                4,
                new CanvasLayerRevisionVector(4, 4, 4, 4, 4),
                4,
                4,
                7));
        var replacementFrame = CreateFrame(
            new HostItem("new", new SpatialBounds(0, 0, 10, 10)),
            revision: 0,
            identity: new CanvasFrameIdentity(
                "session-b",
                0,
                default,
                0,
                0,
                0));

        control.PublishFrame(firstFrame);
        control.PublishFrame(replacementFrame);

        Assert.That(control.ViewModel.VisibleItems[0].Id, Is.EqualTo("new"));
    }

    [Test]
    public void ConsumerHost_FirstViewportMatrix_CoversNavigationInspectionAndLayers()
    {
        var control = new CanvasControl
        {
            SceneSource = new SelectableHostSceneSource(),
            ProviderSet = new NeutralProviderSet()
        };

        control.SetSceneBounds(new SpatialBounds(0, 0, 100, 100));
        control.SetViewportSize(100, 100);
        control.RasterVisible = false;

        var frame = new CanvasFrame(
            CreateFrozenRaster(64, 48),
            [new HostItem("inspection", new SpatialBounds(10, 10, 30, 30))],
            new SpatialBounds(0, 0, 100, 100),
            visibleItemCount: 1,
            totalItemCount: 1,
            width: 64,
            height: 48,
            revision: 1,
            layerPlan: new CanvasLayerPlan(
            [
                new(CanvasLayerKind.Raster, false, 1),
                new(CanvasLayerKind.BackgroundMaterial, true, 1),
                new(CanvasLayerKind.DefectImagery, true, 1),
                new(CanvasLayerKind.TileGrid, true, 1),
                new(CanvasLayerKind.Annotations, true, 1),
                new(CanvasLayerKind.Labels, true, 1),
                new(CanvasLayerKind.Selection, true, 1),
                new(CanvasLayerKind.Pixelometer, true, 1)
            ]));

        control.PublishFrame(frame);
        control.SelectAtViewportPoint(new Point(25, 25));

        Assert.Multiple(() =>
        {
            Assert.That(control.ViewModel.HasScene, Is.True);
            Assert.That(control.ViewModel.SceneBounds, Is.EqualTo(new SpatialBounds(0, 0, 100, 100)));
            Assert.That(control.ViewModel.Viewport.Width, Is.GreaterThan(0));
            Assert.That(control.ViewModel.Viewport.Height, Is.GreaterThan(0));
            Assert.That(control.RasterVisible, Is.False);
            Assert.That(frame.LayerPlan.Layers.Select(layer => layer.Kind),
                Is.EqualTo(Enum.GetValues<CanvasLayerKind>()));
            Assert.That(frame.LayerPlan.IsVisible(CanvasLayerKind.Raster), Is.False);
            Assert.That(control.SelectedItem?.Id, Is.EqualTo("selected"));
        });
    }

    [Test]
    public void ConsumerHost_AcceptedFrameCarriesOrderedLayerPlan()
    {
        var identity = new CanvasFrameIdentity(
            "session-a",
            1,
            new CanvasLayerRevisionVector(3, 4, 5, 6, 7),
            8,
            9,
            10);
        var frame = new CanvasFrame(
            CreateFrozenRaster(64, 48),
            [],
            new SpatialBounds(0, 0, 100, 100),
            visibleItemCount: 0,
            totalItemCount: 0,
            width: 64,
            height: 48,
            revision: 10,
            identity: identity,
            layerPlan: new CanvasLayerPlan(
            [
                new(CanvasLayerKind.Raster, true, 10),
                new(CanvasLayerKind.BackgroundMaterial, true, 3),
                new(CanvasLayerKind.DefectImagery, false, 4),
                new(CanvasLayerKind.TileGrid, true, 5),
                new(CanvasLayerKind.Annotations, true, 6),
                new(CanvasLayerKind.Labels, false, 6),
                new(CanvasLayerKind.Selection, false, 9),
                new(CanvasLayerKind.Pixelometer, true, 7)
            ]));

        var control = new CanvasControl();
        control.PublishFrame(frame);

        Assert.That(
            frame.LayerPlan.Layers.Select(layer => layer.Kind),
            Is.EqualTo(Enum.GetValues<CanvasLayerKind>()));
        Assert.That(frame.LayerPlan.IsVisible(CanvasLayerKind.DefectImagery), Is.False);
    }

    [Test]
    public void ConsumerHost_RejectsMismatchedIntegerAndSemanticRenderSequence()
    {
        var identity = new CanvasFrameIdentity(
            "session-a",
            1,
            default,
            0,
            0,
            renderSequence: 9);

        Assert.Throws<ArgumentException>(() => new CanvasFrame(
            CreateFrozenRaster(64, 48),
            [],
            new SpatialBounds(0, 0, 100, 100),
            visibleItemCount: 0,
            totalItemCount: 0,
            width: 64,
            height: 48,
            revision: 8,
            identity: identity));
    }

    [Test]
    public void ConsumerHost_RejectsUnfrozenRaster()
    {
        var raster = new WriteableBitmap(64, 48, 96, 96, PixelFormats.Bgra32, null);

        Assert.Throws<ArgumentException>(() => new CanvasFrame(
            raster,
            [],
            new SpatialBounds(0, 0, 100, 100),
            visibleItemCount: 0,
            totalItemCount: 0,
            width: 64,
            height: 48));
    }

    [Test]
    public void ConsumerHost_FrameOwnsItemSequence()
    {
        var control = new CanvasControl();
        var items = new List<ICanvasItem>
        {
            new HostItem("a", new SpatialBounds(0, 0, 10, 10))
        };
        var frame = new CanvasFrame(
            CreateFrozenRaster(64, 48),
            items,
            new SpatialBounds(0, 0, 100, 100),
            visibleItemCount: 1,
            totalItemCount: 1,
            width: 64,
            height: 48,
            revision: 1);

        items.Clear();
        control.PublishFrame(frame);

        Assert.That(frame.Items, Has.Count.EqualTo(1));
        Assert.That(control.ViewModel.VisibleItems, Has.Count.EqualTo(1));
    }

    [Test]
    public void ConsumerHost_ControlOwnsTooltipRegistrationAndClearsItOnNextFrame()
    {
        var control = new CanvasControl();
        var visual = new Border();

        control.RegisterItemVisual(visual, "tooltip text");
        var firstTooltip = visual.ToolTip;

        control.PublishFrame(CreateFrame(new HostItem("plain", new SpatialBounds(0, 0, 10, 10)), 1));

        Assert.Multiple(() =>
        {
            Assert.That(firstTooltip, Is.Not.Null);
            Assert.That(firstTooltip!.ToString(), Is.EqualTo("tooltip text"));
            Assert.That(visual.ToolTip, Is.Null);
        });
    }

    [Test]
    public void ConsumerHost_ReusesTooltipWrapperForRetainedVisual()
    {
        var control = new CanvasControl();
        var visual = new Border();

        control.RegisterItemVisual(visual, "tooltip text");
        var firstTooltip = visual.ToolTip;

        control.PublishFrame(CreateFrame(new HostItem("plain", new SpatialBounds(0, 0, 10, 10)), 1));
        control.RegisterItemVisual(visual, "tooltip text");

        Assert.That(visual.ToolTip, Is.SameAs(firstTooltip));
    }

    [Test]
    public void ConsumerHost_DetachingFrameShell_ClearsRegisteredTooltips()
    {
        var control = new CanvasControl();
        var visual = new Border();

        control.PublishFrame(CreateFrame(new HostItem("plain", new SpatialBounds(0, 0, 10, 10)), 1));
        control.RegisterItemVisual(visual, "tooltip text");

        control.DetachFrameShell();

        Assert.That(visual.ToolTip, Is.Null);
    }

    [Test]
    public void ConsumerHost_SceneSourceDependencyProperty_AcceptsHostImplementation()
    {
        var control = new CanvasControl
        {
            SceneSource = new HostSceneSource()
        };

        Assert.Multiple(() =>
        {
            Assert.That(control.SceneSource, Is.Not.Null);
            Assert.That(control.SceneSource!.TotalItemCount, Is.EqualTo(3));
            Assert.That(control.SceneSource!.SceneBounds, Is.EqualTo(new SpatialBounds(0, 0, 100, 100)));
        });

        var visible = control.SceneSource!.QueryVisible(new SpatialBounds(0, 0, 100, 100));
        Assert.That(visible, Has.Count.EqualTo(1));
    }

    [Test]
    public void ConsumerHost_ControlLoadsWithSelfContainedResources()
    {
        // The control must construct without an application-level resource
        // dictionary (ICW-316): StaticResource lookups resolve inside the
        // control's own resources.
        var control = new CanvasControl();

        Assert.That(control, Is.Not.Null);
        Assert.That(control.IsLoadingVisible, Is.False);
    }

    [Test]
    public void ConsumerHost_SelectsItemAtViewportPointAndClearsOnEmptySpace()
    {
        var control = new CanvasControl
        {
            SceneSource = new SelectableHostSceneSource()
        };
        control.SetSceneBounds(new SpatialBounds(0, 0, 100, 100));
        control.SetViewportSize(100, 100);

        var changes = new List<ICanvasItem?>();
        control.SelectionChanged += (_, args) => changes.Add(args.SelectedItem);

        control.SelectAtViewportPoint(new Point(25, 25));
        control.SelectAtViewportPoint(new Point(90, 90));

        Assert.Multiple(() =>
        {
            Assert.That(control.SelectedItem, Is.Null);
            Assert.That(changes, Has.Count.EqualTo(2));
            Assert.That(changes[0]!.Id, Is.EqualTo("selected"));
            Assert.That(changes[1], Is.Null);
        });
    }

    [Test]
    public void ClearingFrameReleasesSelectionAndNotifiesHostOnce()
    {
        var control = new CanvasControl { SceneSource = new SelectableHostSceneSource() };
        control.SelectAtViewportPoint(new Point(25, 25));
        Assert.That(control.SelectedItem, Is.Not.Null);
        var changes = new List<ICanvasItem?>();
        control.SelectionChanged += (_, args) => changes.Add(args.SelectedItem);

        control.ClearFrame();
        control.ClearFrame();

        Assert.That(control.SelectedItem, Is.Null);
        Assert.That(changes, Is.EqualTo(new ICanvasItem?[] { null }));
    }

    [Test]
    public void TwoPanesFollowIndependentlyAndExplicitPauseDisarmsIdleResume()
    {
        var source = new HostSceneSource();
        var first = new CanvasControl { SceneSource = source, FollowLiveEnd = true };
        var second = new CanvasControl { SceneSource = source, FollowLiveEnd = true };
        var grid = new StackPanel { Orientation = Orientation.Horizontal };
        first.Width = second.Width = 200;
        grid.Children.Add(first);
        grid.Children.Add(second);
        var window = new Window { Content = grid, Width = 450, Height = 200, ShowInTaskbar = false };
        void Drain() => first.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        void Idle(CanvasControl pane) => typeof(CanvasControl).GetMethod("OnFollowLiveIdleTimerTick",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(pane, [null, EventArgs.Empty]);
        try
        {
            window.Show();
            source.GrowTo(2000);
            Drain();
            Assert.That(first.ViewModel.Viewport.Bottom, Is.EqualTo(2000).Within(0.01));
            Assert.That(second.ViewModel.Viewport.Bottom, Is.EqualTo(2000).Within(0.01));
            second.PauseFollowLiveEndForManualNavigation();
            second.SetFollowLiveEnd(false);
            Idle(second);
            source.GrowTo(3000);
            Drain();
            Assert.That(first.ViewModel.Viewport.Bottom, Is.EqualTo(3000).Within(0.01));
            Assert.That(second.ViewModel.Viewport.Bottom, Is.EqualTo(2000).Within(0.01));
            Assert.That(second.FollowLiveEnd, Is.False);
            first.PauseFollowLiveEndForManualNavigation();
            Idle(first);
            Assert.That(first.FollowLiveEnd, Is.True);
        }
        finally { window.Close(); }
    }
    [Test]
    public void LiveFollowTracksWorkerUpdatesAndCanPause()
    {
        var source = new HostSceneSource();
        var control = new CanvasControl { SceneSource = source, FollowLiveEnd = true };
        var window = new Window { Content = control, Width = 200, Height = 150, ShowInTaskbar = false };
        try
        {
            window.Show();
            var updates = 0;
            control.ViewportChanged += (_, _) => updates++;
            Task.Run(() =>
            {
                source.GrowTo(1000);
                source.GrowTo(2000);
            }).GetAwaiter().GetResult();
            control.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            Assert.That(control.ViewModel.Viewport.Bottom, Is.EqualTo(2000).Within(0.01));
            Assert.That(updates, Is.EqualTo(1));

            control.FollowLiveEnd = false;
            source.GrowTo(3000);
            control.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            Assert.That(control.ViewModel.Viewport.Bottom, Is.EqualTo(2000).Within(0.01));
        }
        finally
        {
            window.Close();
        }
    }

    [Test]
    public void ReassigningDetailToAnotherViewRejectsLateFramesEvenWhenDefectIdsMatch()
    {
        var bounds = new SpatialBounds(5, 8, 12, 16);
        var topMark = new HostItem("42", bounds);
        var bottomMark = new HostItem("42", bounds);
        var top = new HostSceneSource { Identity = new("top", 1, default, 0, 0, 1), Items = [topMark] };
        var bottom = new HostSceneSource { Identity = new("bottom", 1, default, 0, 0, 1), Items = [bottomMark] };
        var raster = CreateFrozenRaster(32, 32);
        CanvasFrame Frame(HostSceneSource source) =>
            new(raster, source.Items, source.SceneBounds, source.Items.Count, source.Identity);

        var detail = new CanvasControl { SceneSource = top };
        detail.PublishFrame(Frame(top));
        detail.SetSelection(topMark);
        detail.SceneSource = bottom;
        Assert.That(detail.SelectedItem, Is.Null);

        detail.PublishFrame(Frame(bottom));
        detail.SetSelection(bottomMark);
        detail.PublishFrame(Frame(top));
        Assert.That(detail.ViewModel.VisibleItems.Single(), Is.SameAs(bottomMark));
        Assert.That(detail.SelectedItem, Is.SameAs(bottomMark));
    }

    [Test]
    public void TwoMaterialMapsLinkOnlyDownwebAndFocusAnIndependentDetailView()
    {
        var defect = new HostItem("top-mark", new SpatialBounds(30, 420, 6, 3));
        var top = new CanvasControl { SceneSource = new SelectableHostSceneSource(defect) };
        var bottom = new CanvasControl { SceneSource = new HostSceneSource(), BackgroundOverlay = new Grid() };
        var detail = new CanvasControl { SceneSource = top.SceneSource, ReadoutVisibility = Visibility.Collapsed };
        var layout = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var (pane, width, height) in new[] { (top, 220, 200), (bottom, 160, 130), (detail, 110, 90) })
        {
            pane.Width = width;
            pane.Height = height;
            layout.Children.Add(pane);
            pane.SetSceneBounds(new SpatialBounds(0, 0, 100, 2000));
        }
        layout.Measure(new Size(500, 220));
        layout.Arrange(new Rect(0, 0, 500, 220));
        layout.UpdateLayout();

        top.ShowWorldRegion(new SpatialBounds(0, 300, 100, 400), false);
        bottom.ShowWorldRegion(new SpatialBounds(25, 10, 40, 100), false);
        using var link = new VerticalViewportLink(top, bottom);
        Assert.That(bottom.ViewModel.Viewport.Y, Is.EqualTo(300).Within(1e-8));
        Assert.That(bottom.ViewModel.Viewport.Height, Is.EqualTo(400).Within(1e-8));
        Assert.That(bottom.ViewModel.Viewport.Width, Is.EqualTo(40).Within(1e-8));

        bottom.ShowVerticalRange(360, 180);
        var map = top.ViewModel.Viewport;
        Assert.That(map.Y, Is.EqualTo(360).Within(1e-8));
        Assert.That(map.Height, Is.EqualTo(180).Within(1e-8));
        Assert.That(map.Width, Is.EqualTo(100).Within(1e-8));
        top.SelectionChanged += (_, args) =>
        {
            detail.SetSelection(args.SelectedItem);
            if (args.SelectedItem is { } item) detail.ShowWorldRegion(item.Bounds);
        };
        top.SetSelection(defect);
        Assert.That(detail.SelectedItem, Is.SameAs(defect));
        Assert.That(detail.ViewModel.Camera.ScaleX, Is.EqualTo(detail.ViewModel.Camera.ScaleY));
        Assert.That(detail.ViewModel.Camera.ScaleX, Is.GreaterThan(top.ViewModel.Camera.ScaleX));
        Assert.That(top.ViewModel.Viewport, Is.EqualTo(map));
        Assert.That(bottom.SelectedItem, Is.Null);
        Assert.That(detail.BackgroundOverlay, Is.Null);
        link.Dispose();
        bottom.ShowVerticalRange(750, 100);
        Assert.That(top.ViewModel.Viewport, Is.EqualTo(map));
    }

    [Test]
    public void HostLayersRetainTheirOrderAndCanBeReplacedOrDetached()
    {
        var mask = new Image { IsHitTestVisible = false };
        var tools = new Grid();
        var control = new CanvasControl { BackgroundOverlay = mask, ForegroundOverlay = tools };
        var frame = CreateFrame(new HostItem("mark", new SpatialBounds(1, 2, 3, 4)), 1);
        control.PublishFrame(frame);

        var shell = (Grid)control.AnnotationLayer!.Parent;
        var lower = (Decorator)mask.Parent;
        var upper = (Decorator)tools.Parent;
        Assert.That(shell.Children.IndexOf(lower), Is.LessThan(shell.Children.IndexOf(control.AnnotationLayer)));
        Assert.That(shell.Children.IndexOf(upper), Is.GreaterThan(shell.Children.IndexOf(control.AnnotationLayer)));

        control.ClearFrame();
        Assert.That(upper.Visibility, Is.EqualTo(Visibility.Collapsed));
        control.DetachFrameShell();
        control.PublishFrame(frame);
        Assert.That(upper.Visibility, Is.EqualTo(Visibility.Visible));
        Assert.That(upper.Parent, Is.SameAs(control.AnnotationLayer!.Parent));
        control.ForegroundOverlay = new Canvas();
        Assert.That(tools.Parent, Is.Null);
        Assert.That(upper.Child, Is.SameAs(control.ForegroundOverlay));
    }

    [Test]
    public void LosingAnchorPanCaptureHidesAnchorAndRestoresHostCursor()
    {
        var control = new CanvasControl();
        var other = new Button { Content = "Other control" };
        var layout = new DockPanel();
        DockPanel.SetDock(other, Dock.Top);
        layout.Children.Add(other);
        layout.Children.Add(control);
        var window = new Window { Content = layout, Width = 300, Height = 250, ShowInTaskbar = false };
        var previousCursor = Mouse.OverrideCursor;
        try
        {
            window.Show();
            window.UpdateLayout();
            var viewport = (FrameworkElement)control.FindName("ViewportHost");
            var anchor = (FrameworkElement)control.FindName("PanAnchorVisual");
            Mouse.OverrideCursor = Cursors.Hand;
            viewport.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Right)
            {
                RoutedEvent = UIElement.MouseRightButtonDownEvent
            });
            Assert.That(Mouse.Captured, Is.SameAs(viewport));
            Assert.That(anchor.Visibility, Is.EqualTo(Visibility.Visible));

            Assert.That(other.CaptureMouse(), Is.True);
            Assert.That(Mouse.Captured, Is.SameAs(other));
            Assert.That(anchor.Visibility, Is.EqualTo(Visibility.Collapsed));
            Assert.That(Mouse.OverrideCursor, Is.SameAs(Cursors.Hand));
        }
        finally
        {
            other.ReleaseMouseCapture();
            window.Close();
            Mouse.OverrideCursor = previousCursor;
        }
    }

    [Test]
    public void AnchorPanWaitsForAFullFrameBeforeApplyingTheNextStep()
    {
        var control = new CanvasControl();
        var window = new Window { Content = control, Width = 310, Height = 250, ShowInTaskbar = false };
        try
        {
            window.Show();
            window.UpdateLayout();
            control.SetSceneBounds(new SpatialBounds(0, 0, 100_000, 100_000));
            control.SetViewportSize(control.GetViewportSize().Width, control.GetViewportSize().Height);

            const System.Reflection.BindingFlags fields = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(CanvasControl).GetField("_anchorPanOrigin", fields)!.SetValue(control, new Point(10, 10));
            typeof(CanvasControl).GetField("_anchorPanPointer", fields)!.SetValue(control, new Point(10, 700));
            var tick = typeof(CanvasControl).GetMethod("OnAnchorPanTick", fields)!;
            var initial = control.ViewModel.Camera.Capture();

            tick.Invoke(control, [null, EventArgs.Empty]);
            var firstStep = control.ViewModel.Camera.Capture();
            Assert.That(firstStep.OffsetY, Is.Not.EqualTo(initial.OffsetY));
            Assert.That(Math.Abs(firstStep.OffsetY - initial.OffsetY), Is.LessThanOrEqualTo(control.GetViewportSize().Height * 0.1875 + 1));

            tick.Invoke(control, [null, EventArgs.Empty]);
            Assert.That(control.ViewModel.Camera.Capture(), Is.EqualTo(firstStep), "A pending frame must block another camera step.");

            void PublishCurrentFrame(int revision)
            {
                var size = control.GetViewportSize();
                var width = (int)Math.Ceiling(size.Width);
                var height = (int)Math.Ceiling(size.Height);
                var viewport = control.ViewModel.Camera.GetViewportBounds(width, height);
                control.PublishFrame(new CanvasFrame(CreateFrozenRaster(width, height), [], viewport, 0, CanvasFrameIdentity.Default(revision)));
            }

            PublishCurrentFrame(1);

            tick.Invoke(control, [null, EventArgs.Empty]);
            Assert.That(control.ViewModel.Camera.Capture().OffsetY, Is.Not.EqualTo(firstStep.OffsetY), "A matching full frame must release the next step.");
            Assert.That(control.RequiresCompleteFrame, Is.True);

            var viewportHost = (FrameworkElement)control.FindName("ViewportHost");
            Assert.That(viewportHost.CaptureMouse(), Is.True);
            typeof(CanvasControl).GetMethod("OnViewportMouseRightButtonUp", fields)!
                .Invoke(control, [viewportHost, new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Right)
                {
                    RoutedEvent = UIElement.MouseRightButtonUpEvent
                }]);
            Assert.That(control.IsAnchorPanning, Is.False);
            Assert.That(control.RequiresCompleteFrame, Is.True, "Releasing the mouse must not permit a partial replacement.");

            var releasedCamera = control.ViewModel.Camera.Capture();
            PublishCurrentFrame(2);
            window.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ContextIdle);
            Assert.That(control.RequiresCompleteFrame, Is.False, "The final complete frame must release the pan hold.");
            Assert.That(control.ViewModel.Camera.Capture(), Is.EqualTo(releasedCamera),
                "Mouse-up must discard queued anchor velocity instead of moving the viewport through follow-up frames.");
        }
        finally { window.Close(); }
    }

    [Test]
    public void SlowPointerPanDoesNotSelectOnRelease()
    {
        var selected = new HostItem("original", new SpatialBounds(10, 10, 10, 10));
        var control = new CanvasControl { SceneSource = new HostSceneSource { Items = [selected] } };
        var window = new Window { Content = control, Width = 250, Height = 250, ShowInTaskbar = false };
        try
        {
            window.Show();
            window.UpdateLayout();
            control.SetSceneBounds(new SpatialBounds(0, 0, 1000, 1000));
            control.SetSelection(selected);
            var viewport = (FrameworkElement)control.FindName("ViewportHost");
            var start = Mouse.GetPosition(viewport);
            void Raise(RoutedEvent routedEvent) =>
                viewport.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
                {
                    RoutedEvent = routedEvent
                });

            Raise(UIElement.MouseLeftButtonDownEvent);
            Assert.That(Mouse.Captured, Is.SameAs(viewport));
            var before = control.ViewModel.Camera.Capture();
            for (var step = 1; step <= 50; step++)
                control.UpdatePointerPan(new Point(start.X - step, start.Y));
            Assert.That(control.ViewModel.Camera.Capture(), Is.Not.EqualTo(before));
            Raise(UIElement.MouseLeftButtonUpEvent);
            Assert.That(control.SelectedItem, Is.SameAs(selected));
        }
        finally { window.Close(); }
    }

    [Test]
    public void ScrollbarScrubPublishesLatestCompleteTargetBetweenPositions()
    {
        var control = new CanvasControl();
        var window = new Window { Content = control, Width = 310, Height = 250, ShowInTaskbar = false };
        try
        {
            window.Show();
            window.UpdateLayout();
            control.SetSceneBounds(new SpatialBounds(0, 0, 100_000, 100_000));
            control.SetViewportSize(control.GetViewportSize().Width, control.GetViewportSize().Height);

            const System.Reflection.BindingFlags members = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(CanvasControl).GetField("_scrollbarDragAxis", members)!
                .SetValue(control, ViewportScrollbarAxis.Vertical);
            typeof(CanvasControl).GetMethod("PanToScrollbarPosition", members)!
                .Invoke(control, [ViewportScrollbarAxis.Vertical, 0.2]);
            var firstCamera = control.ViewModel.Camera.Capture();
            Assert.That(control.RequiresCompleteFrame, Is.True,
                "Scrollbar movement must hold the last complete raster while visible tile payloads load.");
            typeof(CanvasControl).GetMethod("PanToScrollbarPosition", members)!
                .Invoke(control, [ViewportScrollbarAxis.Vertical, 0.4]);
            Assert.That(control.ViewModel.Camera.Capture(), Is.EqualTo(firstCamera),
                "New thumb positions coalesce while the current complete frame is in flight.");

            typeof(CanvasControl).GetMethod("OnScrollbarThumbMouseLeftButtonUp", members)!
                .Invoke(control, [control.FindName("VerticalScrollbarThumb"), new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
                {
                    RoutedEvent = UIElement.MouseLeftButtonUpEvent
                }]);
            Assert.That(control.RequiresCompleteFrame, Is.True,
                "Releasing a scrollbar thumb must preserve its final-target frame hold.");

            var size = control.GetViewportSize();
            var width = (int)Math.Ceiling(size.Width);
            var height = (int)Math.Ceiling(size.Height);
            var viewport = control.ViewModel.Camera.GetViewportBounds(width, height);
            control.PublishFrame(new CanvasFrame(CreateFrozenRaster(width, height), [], viewport, 0, CanvasFrameIdentity.Default(1)));
            window.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ContextIdle);
            var secondCamera = control.ViewModel.Camera.Capture();
            Assert.That(secondCamera, Is.Not.EqualTo(firstCamera),
                "A complete frame lets the control advance to the latest thumb position while scrubbing.");
            Assert.That(control.RequiresCompleteFrame, Is.True,
                "The latest thumb position must also hold until its full frame is ready.");

            viewport = control.ViewModel.Camera.GetViewportBounds(width, height);
            control.PublishFrame(new CanvasFrame(CreateFrozenRaster(width, height), [], viewport, 0, CanvasFrameIdentity.Default(2)));
            Assert.That(control.RequiresCompleteFrame, Is.False,
                "The final matching complete frame releases the scrollbar hold.");
        }
        finally { window.Close(); }
    }

    [Test]
    public void PointerPanQueuesInputUntilEachCompleteFrameIsPublished()
    {
        var control = new CanvasControl();
        var window = new Window { Content = control, Width = 310, Height = 250, ShowInTaskbar = false };
        try
        {
            window.Show();
            window.UpdateLayout();
            control.SetSceneBounds(new SpatialBounds(0, 0, 100_000, 100_000));
            control.SetViewportSize(control.GetViewportSize().Width, control.GetViewportSize().Height);
            var viewportHost = (FrameworkElement)control.FindName("ViewportHost");
            Assert.That(viewportHost.CaptureMouse(), Is.True);
            typeof(CanvasControl).GetField("_lastPointerPosition", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                .SetValue(control, new Point(100, 100));
            var initial = control.ViewModel.Camera.Capture();

            control.UpdatePointerPan(new Point(100, -100));
            var first = control.ViewModel.Camera.Capture();
            Assert.That(first, Is.Not.EqualTo(initial));
            Assert.That(Math.Abs(first.OffsetY - initial.OffsetY),
                Is.LessThanOrEqualTo(control.GetViewportSize().Height * 0.1875 + 1));

            control.UpdatePointerPan(new Point(100, -300));
            Assert.That(control.ViewModel.Camera.Capture(), Is.EqualTo(first),
                "Incoming drag deltas accumulate without invalidating the in-flight complete frame.");

            var size = control.GetViewportSize();
            var width = (int)Math.Ceiling(size.Width);
            var height = (int)Math.Ceiling(size.Height);
            var viewport = control.ViewModel.Camera.GetViewportBounds(width, height);
            control.PublishFrame(new CanvasFrame(CreateFrozenRaster(width, height), [], viewport, 0, CanvasFrameIdentity.Default(1)));
            window.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ContextIdle);
            Assert.That(control.RequiresCompleteFrame, Is.True,
                "Queued drag motion advances only after a complete frame and immediately requests the next one.");
            Assert.That(control.ViewModel.Camera.Capture(), Is.Not.EqualTo(first));
        }
        finally { window.Close(); }
    }

    [Test]
    public void PointerPanAtSceneBoundaryDoesNotWaitForAFrameThatCannotChange()
    {
        var control = new CanvasControl();
        var window = new Window { Content = control, Width = 310, Height = 250, ShowInTaskbar = false };
        try
        {
            window.Show();
            window.UpdateLayout();
            control.SetSceneBounds(new SpatialBounds(0, 0, 100_000, 100_000));
            control.SetViewportSize(control.GetViewportSize().Width, control.GetViewportSize().Height);
            typeof(CanvasControl).GetField("_lastPointerPosition", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                .SetValue(control, new Point(100, 100));

            control.UpdatePointerPan(new Point(100, 200));

            Assert.That(control.RequiresCompleteFrame, Is.False,
                "A pan clamped at the scene boundary must not leave a completion hold waiting for an unchanged frame.");
        }
        finally { window.Close(); }
    }

    [Test]
    public void RegionDragEditClearAndCenterOrderedCycling()
    {
        var items = new ICanvasItem[]
        {
            new HostItem("last", new SpatialBounds(10, 75, 8, 8)),
            new HostItem("right", new SpatialBounds(35, 20, 8, 8)),
            new HostItem("left", new SpatialBounds(15, 20, 8, 8)),
            new HostItem("overlap", new SpatialBounds(49, 40, 20, 8))
        };
        var source = new HostSceneSource { Items = items };
        var control = new CanvasControl { SceneSource = source };
        var window = new Window { Content = control, Width = 310, Height = 310, ShowInTaskbar = false };
        try
        {
            window.Show();
            window.UpdateLayout();
            control.PublishFrame(CreateFrame(items, 1));
            var layer = (Canvas)control.FindName("RegionLayer");
            var changes = new List<CanvasRegionChangedEventArgs>();
            control.RegionChanged += (_, e) => changes.Add(e);
            Point At(double x, double y) => new(x * layer.ActualWidth / 100, y * layer.ActualHeight / 100);
            Assert.That(control.BeginRegionDrag(At(50, 60), false), Is.True);
            control.EndRegionDrag(At(10, 10));
            control.CycleSelection(true);
            Assert.That(control.SelectedItem?.Id, Is.EqualTo("left"));
            control.CycleSelection(true);
            Assert.That(control.SelectedItem?.Id, Is.EqualTo("right"));
            control.CycleSelection(true);
            Assert.That(control.SelectedItem?.Id, Is.EqualTo("left"));
            Assert.That(control.BeginRegionDrag(At(50, 60), true), Is.True);
            control.EndRegionDrag(At(90, 90));
            control.CycleSelection(false);
            Assert.That(control.SelectedItem?.Id, Is.EqualTo("last"));
            control.BeginRegionDrag(At(25, 25), false);
            control.EndRegionDrag(At(25, 25));
            Assert.That(control.SelectedRegion, Is.Null);
            control.ClearFrame();
            Assert.That(changes.Count, Is.EqualTo(3));
            Assert.That(changes[0].Previous, Is.Null);
            Assert.That(changes[1].Previous, Is.EqualTo(changes[0].Region));
            Assert.That(changes[2].Previous, Is.EqualTo(changes[1].Region));
            Assert.That(changes[2].Region, Is.Null);
        }
        finally
        {
            window.Close();
        }
    }

    private static BitmapSource CreateFrozenRaster(int width, int height)
    {
        var bitmap = new WriteableBitmap(width, height, 96, 96, PixelFormats.Bgra32, null);
        bitmap.Freeze();
        return bitmap;
    }

    private static CanvasControl CreateAnnotationControl(ICanvasItem selectedItem)
    {
        var control = new CanvasControl
        {
            SceneSource = new SelectableHostSceneSource(selectedItem),
            ProviderSet = new NeutralProviderSet()
        };
        control.SetSceneBounds(new SpatialBounds(0, 0, 100, 100));
        control.SetViewportSize(100, 100);
        return control;
    }

    private static Border FindAnnotationVisual(CanvasControl control, ICanvasItem item) =>
        control.AnnotationLayer!.Children.OfType<Border>()
            .Single(element => ReferenceEquals(element.Tag, item));

    private static CanvasFrame CreateFrame(ICanvasItem item, int revision, CanvasFrameIdentity? identity = null) =>
        CreateFrame([item], revision, identity);

    private static CanvasFrame CreateFrame(
        IReadOnlyList<ICanvasItem> items,
        int revision,
        CanvasFrameIdentity? identity = null) => new(
        CreateFrozenRaster(64, 48),
        items,
        new SpatialBounds(0, 0, 100, 100),
        visibleItemCount: items.Count,
        totalItemCount: items.Count,
        width: 64,
        height: 48,
        revision: revision,
        identity: identity);

    private sealed class HostItem : ICanvasItem
    {
        public HostItem(string id, SpatialBounds bounds)
        {
            Id = id;
            Bounds = bounds;
        }

        public string Id { get; }

        public SpatialBounds Bounds { get; }
    }

    private sealed class NeutralProviderSet : ICanvasProviderSet
    {
        public IReadOnlyList<ICanvasLabelProvider> AnnotationLabelProviders { get; } = [];

        public NeutralVisualProvider VisualProvider { get; } = new();

        public ICanvasItemVisualProvider AnnotationVisualProvider => VisualProvider;
    }

    private sealed class NeutralVisualProvider : ICanvasItemVisualProvider
    {
        private string _label = "neutral";
        private string? _tooltip = "neutral tooltip";

        public bool IsEnabled { get; private set; } = true;

        public long Revision { get; private set; }

        public int MaxItems => 8;

        public bool CanProvide(ICanvasItem item) => item is HostItem;

        public int PriorityReads { get; private set; }

        public double GetPriority(ICanvasItem item)
        {
            PriorityReads++;
            return 1;
        }

        public bool ThrowOnVisual { get; set; }

        public CanvasItemVisual GetVisual(ICanvasItem item) => ThrowOnVisual
            ? throw new InvalidOperationException("Visual provider failed.") : new(
            Blue: 32,
            Green: 160,
            Red: 220,
            Alpha: 255,
            Label: _label,
            Tooltip: _tooltip,
            FillMode: CanvasItemFillMode.OutlineAndFill,
            OutlineThickness: 1,
            LabelSize: 10);

        public void ApplyOptions(string label, string? tooltip, bool enabled)
        {
            _label = label;
            _tooltip = tooltip;
            IsEnabled = enabled;
            Revision++;
        }
    }

    private sealed class HostSceneSource : ICanvasSceneSource
    {
        public SpatialBounds SceneBounds { get; private set; } = new(0, 0, 100, 100);

        public void GrowTo(double height)
        {
            SceneBounds = new SpatialBounds(0, 0, 300, height);
            SceneChanged?.Invoke(this, new CanvasSceneChangedEventArgs(Identity));
        }

        public CanvasFrameIdentity Identity { get; init; } = CanvasFrameIdentity.Default();

        public int TotalItemCount => 3;

#pragma warning disable CS0067 // Interface member the fake never raises.
        public event EventHandler<CanvasSceneChangedEventArgs>? SceneChanged;
#pragma warning restore CS0067

        public IReadOnlyList<ICanvasItem> Items { get; init; } = [new HostItem("a", new SpatialBounds(0, 0, 10, 10))];
        public IReadOnlyList<ICanvasItem> QueryVisible(SpatialBounds viewport) => Items;

        public IReadOnlyList<ICanvasItem> QueryPoint(double worldX, double worldY) =>
            [];

        public bool TryReadResidentPixel(double worldX, double worldY, int mipLevel, out CanvasPixelSample sample)
        {
            sample = default;
            return false;
        }
    }

    private sealed class SelectableHostSceneSource : ICanvasSceneSource
    {
        private readonly ICanvasItem _item;

        public SelectableHostSceneSource()
            : this(new HostItem("selected", new SpatialBounds(10, 10, 30, 30)))
        {
        }

        public SelectableHostSceneSource(ICanvasItem item)
        {
            _item = item;
        }

        public SpatialBounds SceneBounds { get; } = new(0, 0, 100, 100);

        public CanvasFrameIdentity Identity { get; } = CanvasFrameIdentity.Default();

        public int TotalItemCount => 1;

#pragma warning disable CS0067
        public event EventHandler<CanvasSceneChangedEventArgs>? SceneChanged;
#pragma warning restore CS0067

        public IReadOnlyList<ICanvasItem> QueryVisible(SpatialBounds viewport) => [_item];

        public IReadOnlyList<ICanvasItem> QueryPoint(double worldX, double worldY) => [_item];

        public bool TryReadResidentPixel(double worldX, double worldY, int mipLevel, out CanvasPixelSample sample)
        {
            sample = default;
            return false;
        }
    }
}
