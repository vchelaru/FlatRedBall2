//Code for Controls/ScrollViewer (Container)
using Gum;
using Gum.Converters;
using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using GumRuntime;
using IGB4.Components.Controls;
using RenderingLibrary.Graphics;
using System.Linq;
namespace IGB4.Components.Controls;
[global::Gum.DataTypes.GumElement("Controls/ScrollViewer", FormsType = typeof(global::Gum.Forms.Controls.ScrollViewer))]
partial class ScrollViewer : global::Gum.Forms.Controls.ScrollViewer
{
    #if UNITY_5_3_OR_NEWER && !GUM_NO_UNITY_ENGINE
    [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    #else
    [global::System.Runtime.CompilerServices.ModuleInitializer]
    #endif
    public static void RegisterRuntimeType()
    {
        var template = new global::Gum.Forms.VisualTemplate((vm, createForms) =>
        {
            var visual = new global::Gum.GueDeriving.ContainerRuntime();
            var element = ObjectFinder.Self.GetRequiredElementSave("Controls/ScrollViewer");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new ScrollViewer(visual);
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(ScrollViewer)] = template;
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(global::Gum.Forms.Controls.ScrollViewer)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("Controls/ScrollViewer", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public enum ScrollBarVisibility
    {
        NoScrollBar,
        VerticalScrollVisible,
        HorizontalScrollVisible,
        BothScrollVisible,
    }
    public enum ScrollViewerCategory
    {
        Enabled,
        Focused,
    }

    private ScrollBarVisibility? _scrollBarVisibilityState;
    public ScrollBarVisibility? ScrollBarVisibilityState
    {
        get => _scrollBarVisibilityState;
        set
        {
            _scrollBarVisibilityState = value;
            var appliedDynamically = false;
            if(!appliedDynamically)
            {
                switch (value)
                {
                    case ScrollBarVisibility.NoScrollBar:
                        this.ClipContainerInstance.Height = -4f;
                        this.ClipContainerInstance.Width = -4f;
                        this.HorizontalScrollBarInstance.Visual.Visible = false;
                        this.HorizontalScrollBarInstance.Visual.Width = -24f;
                        this.VerticalScrollBarInstance.Visual.Height = -24f;
                        this.VerticalScrollBarInstance.Visual.Visible = false;
                        break;
                    case ScrollBarVisibility.VerticalScrollVisible:
                        this.ClipContainerInstance.Height = -4f;
                        this.ClipContainerInstance.Width = -27f;
                        this.HorizontalScrollBarInstance.Visual.Visible = false;
                        this.HorizontalScrollBarInstance.Visual.Width = -24f;
                        this.VerticalScrollBarInstance.Visual.Height = 0f;
                        this.VerticalScrollBarInstance.Visual.Visible = true;
                        break;
                    case ScrollBarVisibility.HorizontalScrollVisible:
                        this.ClipContainerInstance.Height = -27f;
                        this.ClipContainerInstance.Width = -4f;
                        this.HorizontalScrollBarInstance.Visual.Visible = true;
                        this.HorizontalScrollBarInstance.Visual.Width = 0f;
                        this.VerticalScrollBarInstance.Visual.Height = -24f;
                        this.VerticalScrollBarInstance.Visual.Visible = false;
                        break;
                    case ScrollBarVisibility.BothScrollVisible:
                        this.ClipContainerInstance.Height = -27f;
                        this.ClipContainerInstance.Width = -27f;
                        this.HorizontalScrollBarInstance.Visual.Visible = true;
                        this.HorizontalScrollBarInstance.Visual.Width = -24f;
                        this.VerticalScrollBarInstance.Visual.Height = -24f;
                        this.VerticalScrollBarInstance.Visual.Visible = true;
                        break;
                }
            }
        }
    }

    private ScrollViewerCategory? _scrollViewerCategoryState;
    public ScrollViewerCategory? ScrollViewerCategoryState
    {
        get => _scrollViewerCategoryState;
        set
        {
            _scrollViewerCategoryState = value;
            var appliedDynamically = false;
            if(!appliedDynamically)
            {
                switch (value)
                {
                    case ScrollViewerCategory.Enabled:
                        this.FocusedIndicator.Visible = false;
                        break;
                    case ScrollViewerCategory.Focused:
                        this.FocusedIndicator.Visible = true;
                        break;
                }
            }
        }
    }
    public NineSliceRuntime Background { get; protected set; }
    public ScrollBar VerticalScrollBarInstance { get; protected set; }
    public ScrollBar HorizontalScrollBarInstance { get; protected set; }
    public ContainerRuntime ClipContainerInstance { get; protected set; }
    public ContainerRuntime InnerPanelInstance { get; protected set; }
    public NineSliceRuntime FocusedIndicator { get; protected set; }

    public ScrollViewer(InteractiveGue visual) : base(visual)
    {
        InitializeInstancesFromVisual();
        ReactToGeneratedVisual();
        CustomInitialize();
    }
    public ScrollViewer() : base(new ContainerRuntime())
    {

        var wasSuspended = global::Gum.Wireframe.GraphicalUiElement.IsAllLayoutSuspended;
        global::Gum.Wireframe.GraphicalUiElement.IsAllLayoutSuspended = true;
        try
        {
            var elementSave = GetGumElementSave();
            if (elementSave != null)
            {
                this.Visual.Tag = elementSave;
                this.Visual.ElementSave = elementSave;
                global::GumRuntime.ElementSaveExtensions.AddStatesAndCategoriesRecursivelyToGue(this.Visual, elementSave);
            }
            if (this.Visual.ElementSave != null)
            {
                ((global::Gum.GueDeriving.ContainerRuntime)this.Visual).IsRenderTarget = false;
                 
            }

            InitializeInstances();

            ApplyDefaultVariables();
            AssignParents();
            if (elementSave != null)
            {
                var referenceGraph = global::GumRuntime.VariableReferenceGraph.GetFor(elementSave);
                if (referenceGraph.HasRows) referenceGraph.ApplyAll(elementSave, this.Visual);
            }
            this.Visual.AfterFullCreation();
            ReactToGeneratedVisual();
        }
        finally
        {
            global::Gum.Wireframe.GraphicalUiElement.IsAllLayoutSuspended = wasSuspended;
        }
        if (!wasSuspended)
        {
            this.Visual.UpdateFontRecursive();
            this.Visual.UpdateLayout();
            this.Visual.ReevaluateLiveLayoutReferences();
        }
        CustomInitialize();
    }
    protected virtual void InitializeInstances()
    {
        Background = new global::Gum.GueDeriving.NineSliceRuntime();
        Background.ElementSave = ObjectFinder.Self.GetStandardElement("NineSlice");
        if (Background.ElementSave != null) Background.AddStatesAndCategoriesRecursivelyToGue(Background.ElementSave);
        if (Background.ElementSave != null)
        {
            this.Background.Animate = false;
            this.Background.Blend = global::Gum.RenderingLibrary.Blend.Normal;
            this.Background.Height = 64f;
            this.Background.SourceFileName = @"";
            this.Background.Width = 64f;
        }
        Background.AfterFullCreation();
        Background.Tag = this.Visual.ElementSave?.GetInstance("Background");
        Background.ElementGueContainingThis = this.Visual;
        Background.Name = "Background";
        VerticalScrollBarInstance = new IGB4.Components.Controls.ScrollBar();
        VerticalScrollBarInstance.Visual.Tag = this.Visual.ElementSave?.GetInstance("VerticalScrollBarInstance");
        VerticalScrollBarInstance.Visual.ElementGueContainingThis = this.Visual;
        VerticalScrollBarInstance.Name = "VerticalScrollBarInstance";
        HorizontalScrollBarInstance = new IGB4.Components.Controls.ScrollBar();
        HorizontalScrollBarInstance.Visual.Tag = this.Visual.ElementSave?.GetInstance("HorizontalScrollBarInstance");
        HorizontalScrollBarInstance.Visual.ElementGueContainingThis = this.Visual;
        HorizontalScrollBarInstance.Name = "HorizontalScrollBarInstance";
        ClipContainerInstance = new global::Gum.GueDeriving.ContainerRuntime();
        ClipContainerInstance.ElementSave = ObjectFinder.Self.GetStandardElement("Container");
        if (ClipContainerInstance.ElementSave != null) ClipContainerInstance.AddStatesAndCategoriesRecursivelyToGue(ClipContainerInstance.ElementSave);
        if (ClipContainerInstance.ElementSave != null)
        {
            this.ClipContainerInstance.IsRenderTarget = false;
        }
        ClipContainerInstance.AfterFullCreation();
        ClipContainerInstance.Tag = this.Visual.ElementSave?.GetInstance("ClipContainerInstance");
        ClipContainerInstance.ElementGueContainingThis = this.Visual;
        ClipContainerInstance.Name = "ClipContainerInstance";
        InnerPanelInstance = new global::Gum.GueDeriving.ContainerRuntime();
        InnerPanelInstance.ElementSave = ObjectFinder.Self.GetStandardElement("Container");
        if (InnerPanelInstance.ElementSave != null) InnerPanelInstance.AddStatesAndCategoriesRecursivelyToGue(InnerPanelInstance.ElementSave);
        if (InnerPanelInstance.ElementSave != null)
        {
            this.InnerPanelInstance.IsRenderTarget = false;
        }
        InnerPanelInstance.AfterFullCreation();
        InnerPanelInstance.Tag = this.Visual.ElementSave?.GetInstance("InnerPanelInstance");
        InnerPanelInstance.ElementGueContainingThis = this.Visual;
        InnerPanelInstance.Name = "InnerPanelInstance";
        FocusedIndicator = new global::Gum.GueDeriving.NineSliceRuntime();
        FocusedIndicator.ElementSave = ObjectFinder.Self.GetStandardElement("NineSlice");
        if (FocusedIndicator.ElementSave != null) FocusedIndicator.AddStatesAndCategoriesRecursivelyToGue(FocusedIndicator.ElementSave);
        if (FocusedIndicator.ElementSave != null)
        {
            this.FocusedIndicator.Animate = false;
            this.FocusedIndicator.Blend = global::Gum.RenderingLibrary.Blend.Normal;
            this.FocusedIndicator.Height = 64f;
            this.FocusedIndicator.SourceFileName = @"";
            this.FocusedIndicator.Width = 64f;
        }
        FocusedIndicator.AfterFullCreation();
        FocusedIndicator.Tag = this.Visual.ElementSave?.GetInstance("FocusedIndicator");
        FocusedIndicator.ElementGueContainingThis = this.Visual;
        FocusedIndicator.Name = "FocusedIndicator";
    }
    protected virtual void InitializeInstancesFromVisual()
    {
        Background = this.Visual?.GetGraphicalUiElementByName("Background") as global::Gum.GueDeriving.NineSliceRuntime;
        VerticalScrollBarInstance = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<ScrollBar>(this.Visual,"VerticalScrollBarInstance");
        HorizontalScrollBarInstance = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<ScrollBar>(this.Visual,"HorizontalScrollBarInstance");
        ClipContainerInstance = this.Visual?.GetGraphicalUiElementByName("ClipContainerInstance") as global::Gum.GueDeriving.ContainerRuntime;
        InnerPanelInstance = this.Visual?.GetGraphicalUiElementByName("InnerPanelInstance") as global::Gum.GueDeriving.ContainerRuntime;
        FocusedIndicator = this.Visual?.GetGraphicalUiElementByName("FocusedIndicator") as global::Gum.GueDeriving.NineSliceRuntime;
    }
    protected virtual global::Gum.DataTypes.ElementSave GetGumElementSave() => global::Gum.Managers.ObjectFinder.Self.GetElementSave("Controls/ScrollViewer");
    protected virtual void AssignParents()
    {
        this.Visual.AddChild(this.Background);
        this.Visual.AddChild(this.VerticalScrollBarInstance.Visual);
        this.Visual.AddChild(this.HorizontalScrollBarInstance.Visual);
        this.Visual.AddChild(this.ClipContainerInstance);
        ClipContainerInstance.AddChild(InnerPanelInstance);
        this.Visual.AddChild(this.FocusedIndicator);
    }
    protected virtual void ApplyDefaultVariables()
    {
        this.Background.Blue = 80;
        this.Background.Green = 70;
        this.Background.Height = 0f;
        this.Background.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.Background.Red = 70;
        this.Background.SourceFileName = @"UISpriteSheet.png";
        this.Background.TextureAddress = global::Gum.Managers.TextureAddress.Custom;
        this.Background.TextureHeight = 24;
        this.Background.TextureLeft = 24;
        this.Background.TextureTop = 48;
        this.Background.TextureWidth = 24;
        this.Background.Width = 0f;
        this.Background.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.Background.X = 0f;
        this.Background.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.Background.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;
        this.Background.Y = 0f;
        this.Background.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.Background.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;

        this.VerticalScrollBarInstance.Visual.Height = -24f;
        this.VerticalScrollBarInstance.Visual.X = -0f;
        this.VerticalScrollBarInstance.Visual.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Right;
        this.VerticalScrollBarInstance.Visual.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromLarge;
        this.VerticalScrollBarInstance.Visual.Y = 0f;
        this.VerticalScrollBarInstance.Visual.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Top;
        this.VerticalScrollBarInstance.Visual.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;

        this.HorizontalScrollBarInstance.OrientationCategoryState = IGB4.Components.Controls.ScrollBar.OrientationCategory.Horizontal;
        this.HorizontalScrollBarInstance.Visual.Width = -24f;
        this.HorizontalScrollBarInstance.Visual.X = 0f;
        this.HorizontalScrollBarInstance.Visual.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Left;
        this.HorizontalScrollBarInstance.Visual.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
        this.HorizontalScrollBarInstance.Visual.Y = -0f;
        this.HorizontalScrollBarInstance.Visual.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Bottom;
        this.HorizontalScrollBarInstance.Visual.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromLarge;

        this.ClipContainerInstance.ClipsChildren = true;
        this.ClipContainerInstance.Height = -4f;
        this.ClipContainerInstance.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.ClipContainerInstance.Width = -27f;
        this.ClipContainerInstance.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.ClipContainerInstance.X = 2f;
        this.ClipContainerInstance.Y = 2f;
        this.ClipContainerInstance.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Top;
        this.ClipContainerInstance.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;

        this.InnerPanelInstance.ChildrenLayout = global::Gum.Managers.ChildrenLayout.TopToBottomStack;
        this.InnerPanelInstance.Height = 0f;
        this.InnerPanelInstance.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;
        this.InnerPanelInstance.Width = 0f;
        this.InnerPanelInstance.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;

        this.FocusedIndicator.Blue = 25;
        this.FocusedIndicator.Green = 171;
        this.FocusedIndicator.Height = 2f;
        this.FocusedIndicator.HeightUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
        this.FocusedIndicator.Red = 232;
        this.FocusedIndicator.SourceFileName = @"UISpriteSheet.png";
        this.FocusedIndicator.TextureAddress = global::Gum.Managers.TextureAddress.Custom;
        this.FocusedIndicator.TextureHeight = 24;
        this.FocusedIndicator.TextureLeft = 0;
        this.FocusedIndicator.TextureTop = 48;
        this.FocusedIndicator.TextureWidth = 24;
        this.FocusedIndicator.Visible = false;
        this.FocusedIndicator.Width = 0f;
        this.FocusedIndicator.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.FocusedIndicator.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.FocusedIndicator.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;
        this.FocusedIndicator.Y = 2f;
        this.FocusedIndicator.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Top;
        this.FocusedIndicator.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromLarge;

    }
    private bool _isGeneratedVisualBuilt;
    protected override void ReactToVisualChanged()
    {
        if (_isGeneratedVisualBuilt) base.ReactToVisualChanged();
    }
    private void ReactToGeneratedVisual()
    {
        _isGeneratedVisualBuilt = true;
        ReactToVisualChanged();
    }
    partial void CustomInitialize();
}
