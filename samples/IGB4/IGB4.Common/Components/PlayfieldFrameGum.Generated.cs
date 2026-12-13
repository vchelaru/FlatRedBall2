//Code for PlayfieldFrameGum (Container)
using Gum;
using Gum.Converters;
using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using GumRuntime;
using RenderingLibrary.Graphics;
using System.Linq;
namespace IGB4.Components;
[global::Gum.DataTypes.GumElement("PlayfieldFrameGum")]
partial class PlayfieldFrameGum : global::Gum.Forms.Controls.FrameworkElement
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
            var element = ObjectFinder.Self.GetRequiredElementSave("PlayfieldFrameGum");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new PlayfieldFrameGum(visual);
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(PlayfieldFrameGum)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("PlayfieldFrameGum", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public RectangleRuntime Below { get; protected set; }
    public RectangleRuntime BandRounded { get; protected set; }
    public RectangleRuntime BandTop { get; protected set; }
    public RectangleRuntime Walls { get; protected set; }
    public RectangleRuntime WallFootLeft { get; protected set; }
    public RectangleRuntime WallFootRight { get; protected set; }

    public PlayfieldFrameGum(InteractiveGue visual) : base(visual)
    {
        InitializeInstancesFromVisual();
        ReactToGeneratedVisual();
        CustomInitialize();
    }
    public PlayfieldFrameGum() : base(new ContainerRuntime())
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
            this.Visual.Height = 900f;
            this.Visual.Width = 480f;
            this.Visual.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
            this.Visual.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;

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
        Below = new global::Gum.GueDeriving.RectangleRuntime();
        Below.ElementSave = ObjectFinder.Self.GetStandardElement("Rectangle");
        if (Below.ElementSave != null) Below.AddStatesAndCategoriesRecursivelyToGue(Below.ElementSave);
        if (Below.ElementSave != null)
        {
            if ((object)this.Below is global::Gum.Wireframe.InteractiveGue BelowInteractive) BelowInteractive.ExposeChildrenEvents = false;
            this.Below.Alpha2 = 255;
            this.Below.Blue2 = 0;
            this.Below.DropshadowOffsetY = 3f;
            this.Below.GradientInnerRadius = 50f;
            this.Below.GradientOuterRadius = 100f;
            this.Below.GradientX2 = 100f;
            this.Below.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.Below.GradientY2 = 100f;
            this.Below.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.Below.Green2 = 255;
            this.Below.Red2 = 255;
            this.Below.StrokeWidth = 2f;
        }
        Below.AfterFullCreation();
        Below.Tag = this.Visual.ElementSave?.GetInstance("Below");
        Below.ElementGueContainingThis = this.Visual;
        Below.Name = "Below";
        BandRounded = new global::Gum.GueDeriving.RectangleRuntime();
        BandRounded.ElementSave = ObjectFinder.Self.GetStandardElement("Rectangle");
        if (BandRounded.ElementSave != null) BandRounded.AddStatesAndCategoriesRecursivelyToGue(BandRounded.ElementSave);
        if (BandRounded.ElementSave != null)
        {
            if ((object)this.BandRounded is global::Gum.Wireframe.InteractiveGue BandRoundedInteractive) BandRoundedInteractive.ExposeChildrenEvents = false;
            this.BandRounded.Alpha2 = 255;
            this.BandRounded.Blue2 = 0;
            this.BandRounded.DropshadowOffsetY = 3f;
            this.BandRounded.GradientInnerRadius = 50f;
            this.BandRounded.GradientOuterRadius = 100f;
            this.BandRounded.GradientX2 = 100f;
            this.BandRounded.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.BandRounded.GradientY2 = 100f;
            this.BandRounded.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.BandRounded.Green2 = 255;
            this.BandRounded.Red2 = 255;
            this.BandRounded.StrokeWidth = 2f;
        }
        BandRounded.AfterFullCreation();
        BandRounded.Tag = this.Visual.ElementSave?.GetInstance("BandRounded");
        BandRounded.ElementGueContainingThis = this.Visual;
        BandRounded.Name = "BandRounded";
        BandTop = new global::Gum.GueDeriving.RectangleRuntime();
        BandTop.ElementSave = ObjectFinder.Self.GetStandardElement("Rectangle");
        if (BandTop.ElementSave != null) BandTop.AddStatesAndCategoriesRecursivelyToGue(BandTop.ElementSave);
        if (BandTop.ElementSave != null)
        {
            if ((object)this.BandTop is global::Gum.Wireframe.InteractiveGue BandTopInteractive) BandTopInteractive.ExposeChildrenEvents = false;
            this.BandTop.Alpha2 = 255;
            this.BandTop.Blue2 = 0;
            this.BandTop.DropshadowOffsetY = 3f;
            this.BandTop.GradientInnerRadius = 50f;
            this.BandTop.GradientOuterRadius = 100f;
            this.BandTop.GradientX2 = 100f;
            this.BandTop.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.BandTop.GradientY2 = 100f;
            this.BandTop.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.BandTop.Green2 = 255;
            this.BandTop.Red2 = 255;
            this.BandTop.StrokeWidth = 2f;
        }
        BandTop.AfterFullCreation();
        BandTop.Tag = this.Visual.ElementSave?.GetInstance("BandTop");
        BandTop.ElementGueContainingThis = this.Visual;
        BandTop.Name = "BandTop";
        Walls = new global::Gum.GueDeriving.RectangleRuntime();
        Walls.ElementSave = ObjectFinder.Self.GetStandardElement("Rectangle");
        if (Walls.ElementSave != null) Walls.AddStatesAndCategoriesRecursivelyToGue(Walls.ElementSave);
        if (Walls.ElementSave != null)
        {
            if ((object)this.Walls is global::Gum.Wireframe.InteractiveGue WallsInteractive) WallsInteractive.ExposeChildrenEvents = false;
            this.Walls.Alpha2 = 255;
            this.Walls.Blue2 = 0;
            this.Walls.DropshadowOffsetY = 3f;
            this.Walls.GradientInnerRadius = 50f;
            this.Walls.GradientOuterRadius = 100f;
            this.Walls.GradientX2 = 100f;
            this.Walls.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.Walls.GradientY2 = 100f;
            this.Walls.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.Walls.Green2 = 255;
            this.Walls.Red2 = 255;
            this.Walls.StrokeWidth = 2f;
        }
        Walls.AfterFullCreation();
        Walls.Tag = this.Visual.ElementSave?.GetInstance("Walls");
        Walls.ElementGueContainingThis = this.Visual;
        Walls.Name = "Walls";
        WallFootLeft = new global::Gum.GueDeriving.RectangleRuntime();
        WallFootLeft.ElementSave = ObjectFinder.Self.GetStandardElement("Rectangle");
        if (WallFootLeft.ElementSave != null) WallFootLeft.AddStatesAndCategoriesRecursivelyToGue(WallFootLeft.ElementSave);
        if (WallFootLeft.ElementSave != null)
        {
            if ((object)this.WallFootLeft is global::Gum.Wireframe.InteractiveGue WallFootLeftInteractive) WallFootLeftInteractive.ExposeChildrenEvents = false;
            this.WallFootLeft.Alpha2 = 255;
            this.WallFootLeft.Blue2 = 0;
            this.WallFootLeft.DropshadowOffsetY = 3f;
            this.WallFootLeft.GradientInnerRadius = 50f;
            this.WallFootLeft.GradientOuterRadius = 100f;
            this.WallFootLeft.GradientX2 = 100f;
            this.WallFootLeft.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.WallFootLeft.GradientY2 = 100f;
            this.WallFootLeft.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.WallFootLeft.Green2 = 255;
            this.WallFootLeft.Red2 = 255;
            this.WallFootLeft.StrokeWidth = 2f;
        }
        WallFootLeft.AfterFullCreation();
        WallFootLeft.Tag = this.Visual.ElementSave?.GetInstance("WallFootLeft");
        WallFootLeft.ElementGueContainingThis = this.Visual;
        WallFootLeft.Name = "WallFootLeft";
        WallFootRight = new global::Gum.GueDeriving.RectangleRuntime();
        WallFootRight.ElementSave = ObjectFinder.Self.GetStandardElement("Rectangle");
        if (WallFootRight.ElementSave != null) WallFootRight.AddStatesAndCategoriesRecursivelyToGue(WallFootRight.ElementSave);
        if (WallFootRight.ElementSave != null)
        {
            if ((object)this.WallFootRight is global::Gum.Wireframe.InteractiveGue WallFootRightInteractive) WallFootRightInteractive.ExposeChildrenEvents = false;
            this.WallFootRight.Alpha2 = 255;
            this.WallFootRight.Blue2 = 0;
            this.WallFootRight.DropshadowOffsetY = 3f;
            this.WallFootRight.GradientInnerRadius = 50f;
            this.WallFootRight.GradientOuterRadius = 100f;
            this.WallFootRight.GradientX2 = 100f;
            this.WallFootRight.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.WallFootRight.GradientY2 = 100f;
            this.WallFootRight.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.WallFootRight.Green2 = 255;
            this.WallFootRight.Red2 = 255;
            this.WallFootRight.StrokeWidth = 2f;
        }
        WallFootRight.AfterFullCreation();
        WallFootRight.Tag = this.Visual.ElementSave?.GetInstance("WallFootRight");
        WallFootRight.ElementGueContainingThis = this.Visual;
        WallFootRight.Name = "WallFootRight";
    }
    protected virtual void InitializeInstancesFromVisual()
    {
        Below = this.Visual?.GetGraphicalUiElementByName("Below") as global::Gum.GueDeriving.RectangleRuntime;
        BandRounded = this.Visual?.GetGraphicalUiElementByName("BandRounded") as global::Gum.GueDeriving.RectangleRuntime;
        BandTop = this.Visual?.GetGraphicalUiElementByName("BandTop") as global::Gum.GueDeriving.RectangleRuntime;
        Walls = this.Visual?.GetGraphicalUiElementByName("Walls") as global::Gum.GueDeriving.RectangleRuntime;
        WallFootLeft = this.Visual?.GetGraphicalUiElementByName("WallFootLeft") as global::Gum.GueDeriving.RectangleRuntime;
        WallFootRight = this.Visual?.GetGraphicalUiElementByName("WallFootRight") as global::Gum.GueDeriving.RectangleRuntime;
    }
    protected virtual global::Gum.DataTypes.ElementSave GetGumElementSave() => global::Gum.Managers.ObjectFinder.Self.GetElementSave("PlayfieldFrameGum");
    protected virtual void AssignParents()
    {
        this.Visual.AddChild(this.Below);
        this.Visual.AddChild(this.BandRounded);
        this.Visual.AddChild(this.BandTop);
        this.Visual.AddChild(this.Walls);
        this.Visual.AddChild(this.WallFootLeft);
        this.Visual.AddChild(this.WallFootRight);
    }
    protected virtual void ApplyDefaultVariables()
    {
        this.Below.CornerRadius = 0f;
        this.Below.FillBlue = 48;
        this.Below.FillGreen = 24;
        this.Below.FillRed = 18;
        this.Below.Height = 200f;
        this.Below.HeightUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
        this.Below.IsFilled = true;
        this.Below.StrokeWidth = 0f;
        this.Below.Width = 80f;
        this.Below.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.Below.X = 0f;
        this.Below.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.Below.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;
        this.Below.Y = -62f;
        this.Below.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Top;
        this.Below.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromLarge;

        this.BandRounded.CornerRadius = 22f;
        this.BandRounded.FillBlue = 92;
        this.BandRounded.FillGreen = 46;
        this.BandRounded.FillRed = 58;
        this.BandRounded.Height = 62f;
        this.BandRounded.HeightUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
        this.BandRounded.IsFilled = true;
        this.BandRounded.StrokeWidth = 0f;
        this.BandRounded.Width = 0f;
        this.BandRounded.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.BandRounded.X = 0f;
        this.BandRounded.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.BandRounded.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;
        this.BandRounded.Y = 0f;
        this.BandRounded.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Bottom;
        this.BandRounded.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromLarge;

        this.BandTop.CornerRadius = 0f;
        this.BandTop.FillBlue = 92;
        this.BandTop.FillGreen = 46;
        this.BandTop.FillRed = 58;
        this.BandTop.Height = 40f;
        this.BandTop.HeightUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
        this.BandTop.IsFilled = true;
        this.BandTop.StrokeWidth = 0f;
        this.BandTop.Width = 0f;
        this.BandTop.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.BandTop.X = 0f;
        this.BandTop.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.BandTop.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;
        this.BandTop.Y = -22f;
        this.BandTop.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Bottom;
        this.BandTop.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromLarge;

        this.Walls.CornerRadius = 26f;
        this.Walls.Height = -34f;
        this.Walls.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.Walls.IsFilled = false;
        this.Walls.StrokeBlue = 92;
        this.Walls.StrokeGreen = 46;
        this.Walls.StrokeRed = 58;
        this.Walls.StrokeWidth = 14f;
        this.Walls.Width = 0f;
        this.Walls.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.Walls.X = 0f;
        this.Walls.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.Walls.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;
        this.Walls.Y = -14f;
        this.Walls.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Top;

        this.WallFootLeft.CornerRadius = 0f;
        this.WallFootLeft.FillBlue = 92;
        this.WallFootLeft.FillGreen = 46;
        this.WallFootLeft.FillRed = 58;
        this.WallFootLeft.Height = 26f;
        this.WallFootLeft.HeightUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
        this.WallFootLeft.IsFilled = true;
        this.WallFootLeft.StrokeWidth = 0f;
        this.WallFootLeft.Width = 14f;
        this.WallFootLeft.WidthUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
        this.WallFootLeft.X = 0f;
        this.WallFootLeft.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Left;
        this.WallFootLeft.Y = -48f;
        this.WallFootLeft.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Bottom;
        this.WallFootLeft.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromLarge;

        this.WallFootRight.CornerRadius = 0f;
        this.WallFootRight.FillBlue = 92;
        this.WallFootRight.FillGreen = 46;
        this.WallFootRight.FillRed = 58;
        this.WallFootRight.Height = 26f;
        this.WallFootRight.HeightUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
        this.WallFootRight.IsFilled = true;
        this.WallFootRight.StrokeWidth = 0f;
        this.WallFootRight.Width = 14f;
        this.WallFootRight.WidthUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
        this.WallFootRight.X = 0f;
        this.WallFootRight.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Right;
        this.WallFootRight.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromLarge;
        this.WallFootRight.Y = -48f;
        this.WallFootRight.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Bottom;
        this.WallFootRight.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromLarge;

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
