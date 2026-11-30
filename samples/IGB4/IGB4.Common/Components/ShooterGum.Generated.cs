//Code for ShooterGum (Container)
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
[global::Gum.DataTypes.GumElement("ShooterGum")]
partial class ShooterGum : global::Gum.Forms.Controls.FrameworkElement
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
            var element = ObjectFinder.Self.GetRequiredElementSave("ShooterGum");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new ShooterGum(visual);
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(ShooterGum)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("ShooterGum", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public RectangleRuntime Pointer { get; protected set; }
    public CircleRuntime Base { get; protected set; }
    public CircleRuntime RingDot0 { get; protected set; }
    public CircleRuntime RingDot1 { get; protected set; }
    public CircleRuntime RingDot2 { get; protected set; }
    public CircleRuntime RingDot3 { get; protected set; }
    public CircleRuntime RingDot4 { get; protected set; }
    public CircleRuntime RingDot5 { get; protected set; }
    public CircleRuntime RingDot6 { get; protected set; }
    public CircleRuntime RingDot7 { get; protected set; }
    public CircleRuntime RingDot8 { get; protected set; }
    public CircleRuntime RingDot9 { get; protected set; }
    public CircleRuntime RingDot10 { get; protected set; }
    public CircleRuntime RingDot11 { get; protected set; }
    public CircleRuntime RingDot12 { get; protected set; }
    public CircleRuntime RingDot13 { get; protected set; }
    public CircleRuntime RingDot14 { get; protected set; }
    public CircleRuntime RingDot15 { get; protected set; }
    public CircleRuntime RingDot16 { get; protected set; }
    public CircleRuntime RingDot17 { get; protected set; }
    public CircleRuntime RingDot18 { get; protected set; }
    public CircleRuntime RingDot19 { get; protected set; }

    public ShooterGum(InteractiveGue visual) : base(visual)
    {
        InitializeInstancesFromVisual();
        ReactToGeneratedVisual();
        CustomInitialize();
    }
    public ShooterGum() : base(new ContainerRuntime())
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
            this.Visual.Height = 64f;
            this.Visual.Width = 64f;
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
        Pointer = new global::Gum.GueDeriving.RectangleRuntime();
        Pointer.ElementSave = ObjectFinder.Self.GetStandardElement("Rectangle");
        if (Pointer.ElementSave != null) Pointer.AddStatesAndCategoriesRecursivelyToGue(Pointer.ElementSave);
        if (Pointer.ElementSave != null)
        {
            if ((object)this.Pointer is global::Gum.Wireframe.InteractiveGue PointerInteractive) PointerInteractive.ExposeChildrenEvents = false;
            this.Pointer.Alpha2 = 255;
            this.Pointer.Blue2 = 0;
            this.Pointer.DropshadowOffsetY = 3f;
            this.Pointer.GradientInnerRadius = 50f;
            this.Pointer.GradientOuterRadius = 100f;
            this.Pointer.GradientX2 = 100f;
            this.Pointer.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.Pointer.GradientY2 = 100f;
            this.Pointer.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.Pointer.Green2 = 255;
            this.Pointer.Red2 = 255;
            this.Pointer.StrokeWidth = 2f;
        }
        Pointer.AfterFullCreation();
        Pointer.Tag = this.Visual.ElementSave?.GetInstance("Pointer");
        Pointer.ElementGueContainingThis = this.Visual;
        Pointer.Name = "Pointer";
        Base = new global::Gum.GueDeriving.CircleRuntime();
        Base.ElementSave = ObjectFinder.Self.GetStandardElement("Circle");
        if (Base.ElementSave != null) Base.AddStatesAndCategoriesRecursivelyToGue(Base.ElementSave);
        if (Base.ElementSave != null)
        {
            if ((object)this.Base is global::Gum.Wireframe.InteractiveGue BaseInteractive) BaseInteractive.ExposeChildrenEvents = false;
            this.Base.Alpha2 = 255;
            this.Base.Blend = global::Gum.RenderingLibrary.Blend.Normal;
            this.Base.Blue2 = 0;
            this.Base.DropshadowOffsetY = 3f;
            this.Base.GradientInnerRadius = 50f;
            this.Base.GradientOuterRadius = 100f;
            this.Base.GradientX2 = 100f;
            this.Base.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.Base.GradientY2 = 100f;
            this.Base.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.Base.Green2 = 255;
            this.Base.Red2 = 255;
            this.Base.StrokeWidth = 2f;
        }
        Base.AfterFullCreation();
        Base.Tag = this.Visual.ElementSave?.GetInstance("Base");
        Base.ElementGueContainingThis = this.Visual;
        Base.Name = "Base";
        RingDot0 = new global::Gum.GueDeriving.CircleRuntime();
        RingDot0.ElementSave = ObjectFinder.Self.GetStandardElement("Circle");
        if (RingDot0.ElementSave != null) RingDot0.AddStatesAndCategoriesRecursivelyToGue(RingDot0.ElementSave);
        if (RingDot0.ElementSave != null)
        {
            if ((object)this.RingDot0 is global::Gum.Wireframe.InteractiveGue RingDot0Interactive) RingDot0Interactive.ExposeChildrenEvents = false;
            this.RingDot0.Alpha2 = 255;
            this.RingDot0.Blend = global::Gum.RenderingLibrary.Blend.Normal;
            this.RingDot0.Blue2 = 0;
            this.RingDot0.DropshadowOffsetY = 3f;
            this.RingDot0.GradientInnerRadius = 50f;
            this.RingDot0.GradientOuterRadius = 100f;
            this.RingDot0.GradientX2 = 100f;
            this.RingDot0.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot0.GradientY2 = 100f;
            this.RingDot0.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot0.Green2 = 255;
            this.RingDot0.Red2 = 255;
            this.RingDot0.StrokeWidth = 2f;
        }
        RingDot0.AfterFullCreation();
        RingDot0.Tag = this.Visual.ElementSave?.GetInstance("RingDot0");
        RingDot0.ElementGueContainingThis = this.Visual;
        RingDot0.Name = "RingDot0";
        RingDot1 = new global::Gum.GueDeriving.CircleRuntime();
        RingDot1.ElementSave = ObjectFinder.Self.GetStandardElement("Circle");
        if (RingDot1.ElementSave != null) RingDot1.AddStatesAndCategoriesRecursivelyToGue(RingDot1.ElementSave);
        if (RingDot1.ElementSave != null)
        {
            if ((object)this.RingDot1 is global::Gum.Wireframe.InteractiveGue RingDot1Interactive) RingDot1Interactive.ExposeChildrenEvents = false;
            this.RingDot1.Alpha2 = 255;
            this.RingDot1.Blend = global::Gum.RenderingLibrary.Blend.Normal;
            this.RingDot1.Blue2 = 0;
            this.RingDot1.DropshadowOffsetY = 3f;
            this.RingDot1.GradientInnerRadius = 50f;
            this.RingDot1.GradientOuterRadius = 100f;
            this.RingDot1.GradientX2 = 100f;
            this.RingDot1.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot1.GradientY2 = 100f;
            this.RingDot1.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot1.Green2 = 255;
            this.RingDot1.Red2 = 255;
            this.RingDot1.StrokeWidth = 2f;
        }
        RingDot1.AfterFullCreation();
        RingDot1.Tag = this.Visual.ElementSave?.GetInstance("RingDot1");
        RingDot1.ElementGueContainingThis = this.Visual;
        RingDot1.Name = "RingDot1";
        RingDot2 = new global::Gum.GueDeriving.CircleRuntime();
        RingDot2.ElementSave = ObjectFinder.Self.GetStandardElement("Circle");
        if (RingDot2.ElementSave != null) RingDot2.AddStatesAndCategoriesRecursivelyToGue(RingDot2.ElementSave);
        if (RingDot2.ElementSave != null)
        {
            if ((object)this.RingDot2 is global::Gum.Wireframe.InteractiveGue RingDot2Interactive) RingDot2Interactive.ExposeChildrenEvents = false;
            this.RingDot2.Alpha2 = 255;
            this.RingDot2.Blend = global::Gum.RenderingLibrary.Blend.Normal;
            this.RingDot2.Blue2 = 0;
            this.RingDot2.DropshadowOffsetY = 3f;
            this.RingDot2.GradientInnerRadius = 50f;
            this.RingDot2.GradientOuterRadius = 100f;
            this.RingDot2.GradientX2 = 100f;
            this.RingDot2.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot2.GradientY2 = 100f;
            this.RingDot2.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot2.Green2 = 255;
            this.RingDot2.Red2 = 255;
            this.RingDot2.StrokeWidth = 2f;
        }
        RingDot2.AfterFullCreation();
        RingDot2.Tag = this.Visual.ElementSave?.GetInstance("RingDot2");
        RingDot2.ElementGueContainingThis = this.Visual;
        RingDot2.Name = "RingDot2";
        RingDot3 = new global::Gum.GueDeriving.CircleRuntime();
        RingDot3.ElementSave = ObjectFinder.Self.GetStandardElement("Circle");
        if (RingDot3.ElementSave != null) RingDot3.AddStatesAndCategoriesRecursivelyToGue(RingDot3.ElementSave);
        if (RingDot3.ElementSave != null)
        {
            if ((object)this.RingDot3 is global::Gum.Wireframe.InteractiveGue RingDot3Interactive) RingDot3Interactive.ExposeChildrenEvents = false;
            this.RingDot3.Alpha2 = 255;
            this.RingDot3.Blend = global::Gum.RenderingLibrary.Blend.Normal;
            this.RingDot3.Blue2 = 0;
            this.RingDot3.DropshadowOffsetY = 3f;
            this.RingDot3.GradientInnerRadius = 50f;
            this.RingDot3.GradientOuterRadius = 100f;
            this.RingDot3.GradientX2 = 100f;
            this.RingDot3.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot3.GradientY2 = 100f;
            this.RingDot3.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot3.Green2 = 255;
            this.RingDot3.Red2 = 255;
            this.RingDot3.StrokeWidth = 2f;
        }
        RingDot3.AfterFullCreation();
        RingDot3.Tag = this.Visual.ElementSave?.GetInstance("RingDot3");
        RingDot3.ElementGueContainingThis = this.Visual;
        RingDot3.Name = "RingDot3";
        RingDot4 = new global::Gum.GueDeriving.CircleRuntime();
        RingDot4.ElementSave = ObjectFinder.Self.GetStandardElement("Circle");
        if (RingDot4.ElementSave != null) RingDot4.AddStatesAndCategoriesRecursivelyToGue(RingDot4.ElementSave);
        if (RingDot4.ElementSave != null)
        {
            if ((object)this.RingDot4 is global::Gum.Wireframe.InteractiveGue RingDot4Interactive) RingDot4Interactive.ExposeChildrenEvents = false;
            this.RingDot4.Alpha2 = 255;
            this.RingDot4.Blend = global::Gum.RenderingLibrary.Blend.Normal;
            this.RingDot4.Blue2 = 0;
            this.RingDot4.DropshadowOffsetY = 3f;
            this.RingDot4.GradientInnerRadius = 50f;
            this.RingDot4.GradientOuterRadius = 100f;
            this.RingDot4.GradientX2 = 100f;
            this.RingDot4.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot4.GradientY2 = 100f;
            this.RingDot4.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot4.Green2 = 255;
            this.RingDot4.Red2 = 255;
            this.RingDot4.StrokeWidth = 2f;
        }
        RingDot4.AfterFullCreation();
        RingDot4.Tag = this.Visual.ElementSave?.GetInstance("RingDot4");
        RingDot4.ElementGueContainingThis = this.Visual;
        RingDot4.Name = "RingDot4";
        RingDot5 = new global::Gum.GueDeriving.CircleRuntime();
        RingDot5.ElementSave = ObjectFinder.Self.GetStandardElement("Circle");
        if (RingDot5.ElementSave != null) RingDot5.AddStatesAndCategoriesRecursivelyToGue(RingDot5.ElementSave);
        if (RingDot5.ElementSave != null)
        {
            if ((object)this.RingDot5 is global::Gum.Wireframe.InteractiveGue RingDot5Interactive) RingDot5Interactive.ExposeChildrenEvents = false;
            this.RingDot5.Alpha2 = 255;
            this.RingDot5.Blend = global::Gum.RenderingLibrary.Blend.Normal;
            this.RingDot5.Blue2 = 0;
            this.RingDot5.DropshadowOffsetY = 3f;
            this.RingDot5.GradientInnerRadius = 50f;
            this.RingDot5.GradientOuterRadius = 100f;
            this.RingDot5.GradientX2 = 100f;
            this.RingDot5.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot5.GradientY2 = 100f;
            this.RingDot5.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot5.Green2 = 255;
            this.RingDot5.Red2 = 255;
            this.RingDot5.StrokeWidth = 2f;
        }
        RingDot5.AfterFullCreation();
        RingDot5.Tag = this.Visual.ElementSave?.GetInstance("RingDot5");
        RingDot5.ElementGueContainingThis = this.Visual;
        RingDot5.Name = "RingDot5";
        RingDot6 = new global::Gum.GueDeriving.CircleRuntime();
        RingDot6.ElementSave = ObjectFinder.Self.GetStandardElement("Circle");
        if (RingDot6.ElementSave != null) RingDot6.AddStatesAndCategoriesRecursivelyToGue(RingDot6.ElementSave);
        if (RingDot6.ElementSave != null)
        {
            if ((object)this.RingDot6 is global::Gum.Wireframe.InteractiveGue RingDot6Interactive) RingDot6Interactive.ExposeChildrenEvents = false;
            this.RingDot6.Alpha2 = 255;
            this.RingDot6.Blend = global::Gum.RenderingLibrary.Blend.Normal;
            this.RingDot6.Blue2 = 0;
            this.RingDot6.DropshadowOffsetY = 3f;
            this.RingDot6.GradientInnerRadius = 50f;
            this.RingDot6.GradientOuterRadius = 100f;
            this.RingDot6.GradientX2 = 100f;
            this.RingDot6.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot6.GradientY2 = 100f;
            this.RingDot6.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot6.Green2 = 255;
            this.RingDot6.Red2 = 255;
            this.RingDot6.StrokeWidth = 2f;
        }
        RingDot6.AfterFullCreation();
        RingDot6.Tag = this.Visual.ElementSave?.GetInstance("RingDot6");
        RingDot6.ElementGueContainingThis = this.Visual;
        RingDot6.Name = "RingDot6";
        RingDot7 = new global::Gum.GueDeriving.CircleRuntime();
        RingDot7.ElementSave = ObjectFinder.Self.GetStandardElement("Circle");
        if (RingDot7.ElementSave != null) RingDot7.AddStatesAndCategoriesRecursivelyToGue(RingDot7.ElementSave);
        if (RingDot7.ElementSave != null)
        {
            if ((object)this.RingDot7 is global::Gum.Wireframe.InteractiveGue RingDot7Interactive) RingDot7Interactive.ExposeChildrenEvents = false;
            this.RingDot7.Alpha2 = 255;
            this.RingDot7.Blend = global::Gum.RenderingLibrary.Blend.Normal;
            this.RingDot7.Blue2 = 0;
            this.RingDot7.DropshadowOffsetY = 3f;
            this.RingDot7.GradientInnerRadius = 50f;
            this.RingDot7.GradientOuterRadius = 100f;
            this.RingDot7.GradientX2 = 100f;
            this.RingDot7.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot7.GradientY2 = 100f;
            this.RingDot7.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot7.Green2 = 255;
            this.RingDot7.Red2 = 255;
            this.RingDot7.StrokeWidth = 2f;
        }
        RingDot7.AfterFullCreation();
        RingDot7.Tag = this.Visual.ElementSave?.GetInstance("RingDot7");
        RingDot7.ElementGueContainingThis = this.Visual;
        RingDot7.Name = "RingDot7";
        RingDot8 = new global::Gum.GueDeriving.CircleRuntime();
        RingDot8.ElementSave = ObjectFinder.Self.GetStandardElement("Circle");
        if (RingDot8.ElementSave != null) RingDot8.AddStatesAndCategoriesRecursivelyToGue(RingDot8.ElementSave);
        if (RingDot8.ElementSave != null)
        {
            if ((object)this.RingDot8 is global::Gum.Wireframe.InteractiveGue RingDot8Interactive) RingDot8Interactive.ExposeChildrenEvents = false;
            this.RingDot8.Alpha2 = 255;
            this.RingDot8.Blend = global::Gum.RenderingLibrary.Blend.Normal;
            this.RingDot8.Blue2 = 0;
            this.RingDot8.DropshadowOffsetY = 3f;
            this.RingDot8.GradientInnerRadius = 50f;
            this.RingDot8.GradientOuterRadius = 100f;
            this.RingDot8.GradientX2 = 100f;
            this.RingDot8.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot8.GradientY2 = 100f;
            this.RingDot8.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot8.Green2 = 255;
            this.RingDot8.Red2 = 255;
            this.RingDot8.StrokeWidth = 2f;
        }
        RingDot8.AfterFullCreation();
        RingDot8.Tag = this.Visual.ElementSave?.GetInstance("RingDot8");
        RingDot8.ElementGueContainingThis = this.Visual;
        RingDot8.Name = "RingDot8";
        RingDot9 = new global::Gum.GueDeriving.CircleRuntime();
        RingDot9.ElementSave = ObjectFinder.Self.GetStandardElement("Circle");
        if (RingDot9.ElementSave != null) RingDot9.AddStatesAndCategoriesRecursivelyToGue(RingDot9.ElementSave);
        if (RingDot9.ElementSave != null)
        {
            if ((object)this.RingDot9 is global::Gum.Wireframe.InteractiveGue RingDot9Interactive) RingDot9Interactive.ExposeChildrenEvents = false;
            this.RingDot9.Alpha2 = 255;
            this.RingDot9.Blend = global::Gum.RenderingLibrary.Blend.Normal;
            this.RingDot9.Blue2 = 0;
            this.RingDot9.DropshadowOffsetY = 3f;
            this.RingDot9.GradientInnerRadius = 50f;
            this.RingDot9.GradientOuterRadius = 100f;
            this.RingDot9.GradientX2 = 100f;
            this.RingDot9.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot9.GradientY2 = 100f;
            this.RingDot9.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot9.Green2 = 255;
            this.RingDot9.Red2 = 255;
            this.RingDot9.StrokeWidth = 2f;
        }
        RingDot9.AfterFullCreation();
        RingDot9.Tag = this.Visual.ElementSave?.GetInstance("RingDot9");
        RingDot9.ElementGueContainingThis = this.Visual;
        RingDot9.Name = "RingDot9";
        RingDot10 = new global::Gum.GueDeriving.CircleRuntime();
        RingDot10.ElementSave = ObjectFinder.Self.GetStandardElement("Circle");
        if (RingDot10.ElementSave != null) RingDot10.AddStatesAndCategoriesRecursivelyToGue(RingDot10.ElementSave);
        if (RingDot10.ElementSave != null)
        {
            if ((object)this.RingDot10 is global::Gum.Wireframe.InteractiveGue RingDot10Interactive) RingDot10Interactive.ExposeChildrenEvents = false;
            this.RingDot10.Alpha2 = 255;
            this.RingDot10.Blend = global::Gum.RenderingLibrary.Blend.Normal;
            this.RingDot10.Blue2 = 0;
            this.RingDot10.DropshadowOffsetY = 3f;
            this.RingDot10.GradientInnerRadius = 50f;
            this.RingDot10.GradientOuterRadius = 100f;
            this.RingDot10.GradientX2 = 100f;
            this.RingDot10.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot10.GradientY2 = 100f;
            this.RingDot10.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot10.Green2 = 255;
            this.RingDot10.Red2 = 255;
            this.RingDot10.StrokeWidth = 2f;
        }
        RingDot10.AfterFullCreation();
        RingDot10.Tag = this.Visual.ElementSave?.GetInstance("RingDot10");
        RingDot10.ElementGueContainingThis = this.Visual;
        RingDot10.Name = "RingDot10";
        RingDot11 = new global::Gum.GueDeriving.CircleRuntime();
        RingDot11.ElementSave = ObjectFinder.Self.GetStandardElement("Circle");
        if (RingDot11.ElementSave != null) RingDot11.AddStatesAndCategoriesRecursivelyToGue(RingDot11.ElementSave);
        if (RingDot11.ElementSave != null)
        {
            if ((object)this.RingDot11 is global::Gum.Wireframe.InteractiveGue RingDot11Interactive) RingDot11Interactive.ExposeChildrenEvents = false;
            this.RingDot11.Alpha2 = 255;
            this.RingDot11.Blend = global::Gum.RenderingLibrary.Blend.Normal;
            this.RingDot11.Blue2 = 0;
            this.RingDot11.DropshadowOffsetY = 3f;
            this.RingDot11.GradientInnerRadius = 50f;
            this.RingDot11.GradientOuterRadius = 100f;
            this.RingDot11.GradientX2 = 100f;
            this.RingDot11.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot11.GradientY2 = 100f;
            this.RingDot11.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot11.Green2 = 255;
            this.RingDot11.Red2 = 255;
            this.RingDot11.StrokeWidth = 2f;
        }
        RingDot11.AfterFullCreation();
        RingDot11.Tag = this.Visual.ElementSave?.GetInstance("RingDot11");
        RingDot11.ElementGueContainingThis = this.Visual;
        RingDot11.Name = "RingDot11";
        RingDot12 = new global::Gum.GueDeriving.CircleRuntime();
        RingDot12.ElementSave = ObjectFinder.Self.GetStandardElement("Circle");
        if (RingDot12.ElementSave != null) RingDot12.AddStatesAndCategoriesRecursivelyToGue(RingDot12.ElementSave);
        if (RingDot12.ElementSave != null)
        {
            if ((object)this.RingDot12 is global::Gum.Wireframe.InteractiveGue RingDot12Interactive) RingDot12Interactive.ExposeChildrenEvents = false;
            this.RingDot12.Alpha2 = 255;
            this.RingDot12.Blend = global::Gum.RenderingLibrary.Blend.Normal;
            this.RingDot12.Blue2 = 0;
            this.RingDot12.DropshadowOffsetY = 3f;
            this.RingDot12.GradientInnerRadius = 50f;
            this.RingDot12.GradientOuterRadius = 100f;
            this.RingDot12.GradientX2 = 100f;
            this.RingDot12.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot12.GradientY2 = 100f;
            this.RingDot12.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot12.Green2 = 255;
            this.RingDot12.Red2 = 255;
            this.RingDot12.StrokeWidth = 2f;
        }
        RingDot12.AfterFullCreation();
        RingDot12.Tag = this.Visual.ElementSave?.GetInstance("RingDot12");
        RingDot12.ElementGueContainingThis = this.Visual;
        RingDot12.Name = "RingDot12";
        RingDot13 = new global::Gum.GueDeriving.CircleRuntime();
        RingDot13.ElementSave = ObjectFinder.Self.GetStandardElement("Circle");
        if (RingDot13.ElementSave != null) RingDot13.AddStatesAndCategoriesRecursivelyToGue(RingDot13.ElementSave);
        if (RingDot13.ElementSave != null)
        {
            if ((object)this.RingDot13 is global::Gum.Wireframe.InteractiveGue RingDot13Interactive) RingDot13Interactive.ExposeChildrenEvents = false;
            this.RingDot13.Alpha2 = 255;
            this.RingDot13.Blend = global::Gum.RenderingLibrary.Blend.Normal;
            this.RingDot13.Blue2 = 0;
            this.RingDot13.DropshadowOffsetY = 3f;
            this.RingDot13.GradientInnerRadius = 50f;
            this.RingDot13.GradientOuterRadius = 100f;
            this.RingDot13.GradientX2 = 100f;
            this.RingDot13.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot13.GradientY2 = 100f;
            this.RingDot13.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot13.Green2 = 255;
            this.RingDot13.Red2 = 255;
            this.RingDot13.StrokeWidth = 2f;
        }
        RingDot13.AfterFullCreation();
        RingDot13.Tag = this.Visual.ElementSave?.GetInstance("RingDot13");
        RingDot13.ElementGueContainingThis = this.Visual;
        RingDot13.Name = "RingDot13";
        RingDot14 = new global::Gum.GueDeriving.CircleRuntime();
        RingDot14.ElementSave = ObjectFinder.Self.GetStandardElement("Circle");
        if (RingDot14.ElementSave != null) RingDot14.AddStatesAndCategoriesRecursivelyToGue(RingDot14.ElementSave);
        if (RingDot14.ElementSave != null)
        {
            if ((object)this.RingDot14 is global::Gum.Wireframe.InteractiveGue RingDot14Interactive) RingDot14Interactive.ExposeChildrenEvents = false;
            this.RingDot14.Alpha2 = 255;
            this.RingDot14.Blend = global::Gum.RenderingLibrary.Blend.Normal;
            this.RingDot14.Blue2 = 0;
            this.RingDot14.DropshadowOffsetY = 3f;
            this.RingDot14.GradientInnerRadius = 50f;
            this.RingDot14.GradientOuterRadius = 100f;
            this.RingDot14.GradientX2 = 100f;
            this.RingDot14.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot14.GradientY2 = 100f;
            this.RingDot14.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot14.Green2 = 255;
            this.RingDot14.Red2 = 255;
            this.RingDot14.StrokeWidth = 2f;
        }
        RingDot14.AfterFullCreation();
        RingDot14.Tag = this.Visual.ElementSave?.GetInstance("RingDot14");
        RingDot14.ElementGueContainingThis = this.Visual;
        RingDot14.Name = "RingDot14";
        RingDot15 = new global::Gum.GueDeriving.CircleRuntime();
        RingDot15.ElementSave = ObjectFinder.Self.GetStandardElement("Circle");
        if (RingDot15.ElementSave != null) RingDot15.AddStatesAndCategoriesRecursivelyToGue(RingDot15.ElementSave);
        if (RingDot15.ElementSave != null)
        {
            if ((object)this.RingDot15 is global::Gum.Wireframe.InteractiveGue RingDot15Interactive) RingDot15Interactive.ExposeChildrenEvents = false;
            this.RingDot15.Alpha2 = 255;
            this.RingDot15.Blend = global::Gum.RenderingLibrary.Blend.Normal;
            this.RingDot15.Blue2 = 0;
            this.RingDot15.DropshadowOffsetY = 3f;
            this.RingDot15.GradientInnerRadius = 50f;
            this.RingDot15.GradientOuterRadius = 100f;
            this.RingDot15.GradientX2 = 100f;
            this.RingDot15.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot15.GradientY2 = 100f;
            this.RingDot15.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot15.Green2 = 255;
            this.RingDot15.Red2 = 255;
            this.RingDot15.StrokeWidth = 2f;
        }
        RingDot15.AfterFullCreation();
        RingDot15.Tag = this.Visual.ElementSave?.GetInstance("RingDot15");
        RingDot15.ElementGueContainingThis = this.Visual;
        RingDot15.Name = "RingDot15";
        RingDot16 = new global::Gum.GueDeriving.CircleRuntime();
        RingDot16.ElementSave = ObjectFinder.Self.GetStandardElement("Circle");
        if (RingDot16.ElementSave != null) RingDot16.AddStatesAndCategoriesRecursivelyToGue(RingDot16.ElementSave);
        if (RingDot16.ElementSave != null)
        {
            if ((object)this.RingDot16 is global::Gum.Wireframe.InteractiveGue RingDot16Interactive) RingDot16Interactive.ExposeChildrenEvents = false;
            this.RingDot16.Alpha2 = 255;
            this.RingDot16.Blend = global::Gum.RenderingLibrary.Blend.Normal;
            this.RingDot16.Blue2 = 0;
            this.RingDot16.DropshadowOffsetY = 3f;
            this.RingDot16.GradientInnerRadius = 50f;
            this.RingDot16.GradientOuterRadius = 100f;
            this.RingDot16.GradientX2 = 100f;
            this.RingDot16.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot16.GradientY2 = 100f;
            this.RingDot16.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot16.Green2 = 255;
            this.RingDot16.Red2 = 255;
            this.RingDot16.StrokeWidth = 2f;
        }
        RingDot16.AfterFullCreation();
        RingDot16.Tag = this.Visual.ElementSave?.GetInstance("RingDot16");
        RingDot16.ElementGueContainingThis = this.Visual;
        RingDot16.Name = "RingDot16";
        RingDot17 = new global::Gum.GueDeriving.CircleRuntime();
        RingDot17.ElementSave = ObjectFinder.Self.GetStandardElement("Circle");
        if (RingDot17.ElementSave != null) RingDot17.AddStatesAndCategoriesRecursivelyToGue(RingDot17.ElementSave);
        if (RingDot17.ElementSave != null)
        {
            if ((object)this.RingDot17 is global::Gum.Wireframe.InteractiveGue RingDot17Interactive) RingDot17Interactive.ExposeChildrenEvents = false;
            this.RingDot17.Alpha2 = 255;
            this.RingDot17.Blend = global::Gum.RenderingLibrary.Blend.Normal;
            this.RingDot17.Blue2 = 0;
            this.RingDot17.DropshadowOffsetY = 3f;
            this.RingDot17.GradientInnerRadius = 50f;
            this.RingDot17.GradientOuterRadius = 100f;
            this.RingDot17.GradientX2 = 100f;
            this.RingDot17.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot17.GradientY2 = 100f;
            this.RingDot17.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot17.Green2 = 255;
            this.RingDot17.Red2 = 255;
            this.RingDot17.StrokeWidth = 2f;
        }
        RingDot17.AfterFullCreation();
        RingDot17.Tag = this.Visual.ElementSave?.GetInstance("RingDot17");
        RingDot17.ElementGueContainingThis = this.Visual;
        RingDot17.Name = "RingDot17";
        RingDot18 = new global::Gum.GueDeriving.CircleRuntime();
        RingDot18.ElementSave = ObjectFinder.Self.GetStandardElement("Circle");
        if (RingDot18.ElementSave != null) RingDot18.AddStatesAndCategoriesRecursivelyToGue(RingDot18.ElementSave);
        if (RingDot18.ElementSave != null)
        {
            if ((object)this.RingDot18 is global::Gum.Wireframe.InteractiveGue RingDot18Interactive) RingDot18Interactive.ExposeChildrenEvents = false;
            this.RingDot18.Alpha2 = 255;
            this.RingDot18.Blend = global::Gum.RenderingLibrary.Blend.Normal;
            this.RingDot18.Blue2 = 0;
            this.RingDot18.DropshadowOffsetY = 3f;
            this.RingDot18.GradientInnerRadius = 50f;
            this.RingDot18.GradientOuterRadius = 100f;
            this.RingDot18.GradientX2 = 100f;
            this.RingDot18.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot18.GradientY2 = 100f;
            this.RingDot18.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot18.Green2 = 255;
            this.RingDot18.Red2 = 255;
            this.RingDot18.StrokeWidth = 2f;
        }
        RingDot18.AfterFullCreation();
        RingDot18.Tag = this.Visual.ElementSave?.GetInstance("RingDot18");
        RingDot18.ElementGueContainingThis = this.Visual;
        RingDot18.Name = "RingDot18";
        RingDot19 = new global::Gum.GueDeriving.CircleRuntime();
        RingDot19.ElementSave = ObjectFinder.Self.GetStandardElement("Circle");
        if (RingDot19.ElementSave != null) RingDot19.AddStatesAndCategoriesRecursivelyToGue(RingDot19.ElementSave);
        if (RingDot19.ElementSave != null)
        {
            if ((object)this.RingDot19 is global::Gum.Wireframe.InteractiveGue RingDot19Interactive) RingDot19Interactive.ExposeChildrenEvents = false;
            this.RingDot19.Alpha2 = 255;
            this.RingDot19.Blend = global::Gum.RenderingLibrary.Blend.Normal;
            this.RingDot19.Blue2 = 0;
            this.RingDot19.DropshadowOffsetY = 3f;
            this.RingDot19.GradientInnerRadius = 50f;
            this.RingDot19.GradientOuterRadius = 100f;
            this.RingDot19.GradientX2 = 100f;
            this.RingDot19.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot19.GradientY2 = 100f;
            this.RingDot19.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.RingDot19.Green2 = 255;
            this.RingDot19.Red2 = 255;
            this.RingDot19.StrokeWidth = 2f;
        }
        RingDot19.AfterFullCreation();
        RingDot19.Tag = this.Visual.ElementSave?.GetInstance("RingDot19");
        RingDot19.ElementGueContainingThis = this.Visual;
        RingDot19.Name = "RingDot19";
    }
    protected virtual void InitializeInstancesFromVisual()
    {
        Pointer = this.Visual?.GetGraphicalUiElementByName("Pointer") as global::Gum.GueDeriving.RectangleRuntime;
        Base = this.Visual?.GetGraphicalUiElementByName("Base") as global::Gum.GueDeriving.CircleRuntime;
        RingDot0 = this.Visual?.GetGraphicalUiElementByName("RingDot0") as global::Gum.GueDeriving.CircleRuntime;
        RingDot1 = this.Visual?.GetGraphicalUiElementByName("RingDot1") as global::Gum.GueDeriving.CircleRuntime;
        RingDot2 = this.Visual?.GetGraphicalUiElementByName("RingDot2") as global::Gum.GueDeriving.CircleRuntime;
        RingDot3 = this.Visual?.GetGraphicalUiElementByName("RingDot3") as global::Gum.GueDeriving.CircleRuntime;
        RingDot4 = this.Visual?.GetGraphicalUiElementByName("RingDot4") as global::Gum.GueDeriving.CircleRuntime;
        RingDot5 = this.Visual?.GetGraphicalUiElementByName("RingDot5") as global::Gum.GueDeriving.CircleRuntime;
        RingDot6 = this.Visual?.GetGraphicalUiElementByName("RingDot6") as global::Gum.GueDeriving.CircleRuntime;
        RingDot7 = this.Visual?.GetGraphicalUiElementByName("RingDot7") as global::Gum.GueDeriving.CircleRuntime;
        RingDot8 = this.Visual?.GetGraphicalUiElementByName("RingDot8") as global::Gum.GueDeriving.CircleRuntime;
        RingDot9 = this.Visual?.GetGraphicalUiElementByName("RingDot9") as global::Gum.GueDeriving.CircleRuntime;
        RingDot10 = this.Visual?.GetGraphicalUiElementByName("RingDot10") as global::Gum.GueDeriving.CircleRuntime;
        RingDot11 = this.Visual?.GetGraphicalUiElementByName("RingDot11") as global::Gum.GueDeriving.CircleRuntime;
        RingDot12 = this.Visual?.GetGraphicalUiElementByName("RingDot12") as global::Gum.GueDeriving.CircleRuntime;
        RingDot13 = this.Visual?.GetGraphicalUiElementByName("RingDot13") as global::Gum.GueDeriving.CircleRuntime;
        RingDot14 = this.Visual?.GetGraphicalUiElementByName("RingDot14") as global::Gum.GueDeriving.CircleRuntime;
        RingDot15 = this.Visual?.GetGraphicalUiElementByName("RingDot15") as global::Gum.GueDeriving.CircleRuntime;
        RingDot16 = this.Visual?.GetGraphicalUiElementByName("RingDot16") as global::Gum.GueDeriving.CircleRuntime;
        RingDot17 = this.Visual?.GetGraphicalUiElementByName("RingDot17") as global::Gum.GueDeriving.CircleRuntime;
        RingDot18 = this.Visual?.GetGraphicalUiElementByName("RingDot18") as global::Gum.GueDeriving.CircleRuntime;
        RingDot19 = this.Visual?.GetGraphicalUiElementByName("RingDot19") as global::Gum.GueDeriving.CircleRuntime;
    }
    protected virtual global::Gum.DataTypes.ElementSave GetGumElementSave() => global::Gum.Managers.ObjectFinder.Self.GetElementSave("ShooterGum");
    protected virtual void AssignParents()
    {
        this.Visual.AddChild(this.Pointer);
        this.Visual.AddChild(this.Base);
        this.Visual.AddChild(this.RingDot0);
        this.Visual.AddChild(this.RingDot1);
        this.Visual.AddChild(this.RingDot2);
        this.Visual.AddChild(this.RingDot3);
        this.Visual.AddChild(this.RingDot4);
        this.Visual.AddChild(this.RingDot5);
        this.Visual.AddChild(this.RingDot6);
        this.Visual.AddChild(this.RingDot7);
        this.Visual.AddChild(this.RingDot8);
        this.Visual.AddChild(this.RingDot9);
        this.Visual.AddChild(this.RingDot10);
        this.Visual.AddChild(this.RingDot11);
        this.Visual.AddChild(this.RingDot12);
        this.Visual.AddChild(this.RingDot13);
        this.Visual.AddChild(this.RingDot14);
        this.Visual.AddChild(this.RingDot15);
        this.Visual.AddChild(this.RingDot16);
        this.Visual.AddChild(this.RingDot17);
        this.Visual.AddChild(this.RingDot18);
        this.Visual.AddChild(this.RingDot19);
    }
    protected virtual void ApplyDefaultVariables()
    {
        this.Pointer.FillBlue = 232;
        this.Pointer.FillGreen = 120;
        this.Pointer.FillRed = 168;
        this.Pointer.Height = 16f;
        this.Pointer.IsFilled = true;
        this.Pointer.Rotation = 45f;
        this.Pointer.StrokeWidth = 0f;
        this.Pointer.Width = 16f;
        this.Pointer.X = 0f;
        this.Pointer.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.Pointer.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;
        this.Pointer.Y = 12f;
        this.Pointer.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.Pointer.YUnits = global::Gum.Converters.GeneralUnitType.Percentage;

        this.Base.FillBlue = 92;
        this.Base.FillGreen = 46;
        this.Base.FillRed = 58;
        this.Base.Height = 76f;
        this.Base.HeightUnits = global::Gum.DataTypes.DimensionUnitType.PercentageOfParent;
        this.Base.IsFilled = true;
        this.Base.StrokeBlue = 170;
        this.Base.StrokeGreen = 100;
        this.Base.StrokeRed = 120;
        this.Base.StrokeWidth = 2f;
        this.Base.Width = 76f;
        this.Base.WidthUnits = global::Gum.DataTypes.DimensionUnitType.PercentageOfParent;
        this.Base.X = 0f;
        this.Base.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.Base.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;
        this.Base.Y = 0f;
        this.Base.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.Base.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;

        this.RingDot0.FillAlpha = 110;
        this.RingDot0.FillBlue = 255;
        this.RingDot0.FillGreen = 225;
        this.RingDot0.FillRed = 230;
        this.RingDot0.Height = 3f;
        this.RingDot0.IsFilled = true;
        this.RingDot0.StrokeWidth = 0f;
        this.RingDot0.Width = 3f;
        this.RingDot0.X = 100f;
        this.RingDot0.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.RingDot0.XUnits = global::Gum.Converters.GeneralUnitType.Percentage;
        this.RingDot0.Y = 50f;
        this.RingDot0.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.RingDot0.YUnits = global::Gum.Converters.GeneralUnitType.Percentage;

        this.RingDot1.FillAlpha = 110;
        this.RingDot1.FillBlue = 255;
        this.RingDot1.FillGreen = 225;
        this.RingDot1.FillRed = 230;
        this.RingDot1.Height = 3f;
        this.RingDot1.IsFilled = true;
        this.RingDot1.StrokeWidth = 0f;
        this.RingDot1.Width = 3f;
        this.RingDot1.X = 97.55f;
        this.RingDot1.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.RingDot1.XUnits = global::Gum.Converters.GeneralUnitType.Percentage;
        this.RingDot1.Y = 65.45f;
        this.RingDot1.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.RingDot1.YUnits = global::Gum.Converters.GeneralUnitType.Percentage;

        this.RingDot2.FillAlpha = 110;
        this.RingDot2.FillBlue = 255;
        this.RingDot2.FillGreen = 225;
        this.RingDot2.FillRed = 230;
        this.RingDot2.Height = 3f;
        this.RingDot2.IsFilled = true;
        this.RingDot2.StrokeWidth = 0f;
        this.RingDot2.Width = 3f;
        this.RingDot2.X = 90.45f;
        this.RingDot2.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.RingDot2.XUnits = global::Gum.Converters.GeneralUnitType.Percentage;
        this.RingDot2.Y = 79.39f;
        this.RingDot2.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.RingDot2.YUnits = global::Gum.Converters.GeneralUnitType.Percentage;

        this.RingDot3.FillAlpha = 110;
        this.RingDot3.FillBlue = 255;
        this.RingDot3.FillGreen = 225;
        this.RingDot3.FillRed = 230;
        this.RingDot3.Height = 3f;
        this.RingDot3.IsFilled = true;
        this.RingDot3.StrokeWidth = 0f;
        this.RingDot3.Width = 3f;
        this.RingDot3.X = 79.39f;
        this.RingDot3.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.RingDot3.XUnits = global::Gum.Converters.GeneralUnitType.Percentage;
        this.RingDot3.Y = 90.45f;
        this.RingDot3.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.RingDot3.YUnits = global::Gum.Converters.GeneralUnitType.Percentage;

        this.RingDot4.FillAlpha = 110;
        this.RingDot4.FillBlue = 255;
        this.RingDot4.FillGreen = 225;
        this.RingDot4.FillRed = 230;
        this.RingDot4.Height = 3f;
        this.RingDot4.IsFilled = true;
        this.RingDot4.StrokeWidth = 0f;
        this.RingDot4.Width = 3f;
        this.RingDot4.X = 65.45f;
        this.RingDot4.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.RingDot4.XUnits = global::Gum.Converters.GeneralUnitType.Percentage;
        this.RingDot4.Y = 97.55f;
        this.RingDot4.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.RingDot4.YUnits = global::Gum.Converters.GeneralUnitType.Percentage;

        this.RingDot5.FillAlpha = 110;
        this.RingDot5.FillBlue = 255;
        this.RingDot5.FillGreen = 225;
        this.RingDot5.FillRed = 230;
        this.RingDot5.Height = 3f;
        this.RingDot5.IsFilled = true;
        this.RingDot5.StrokeWidth = 0f;
        this.RingDot5.Width = 3f;
        this.RingDot5.X = 50f;
        this.RingDot5.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.RingDot5.XUnits = global::Gum.Converters.GeneralUnitType.Percentage;
        this.RingDot5.Y = 100f;
        this.RingDot5.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.RingDot5.YUnits = global::Gum.Converters.GeneralUnitType.Percentage;

        this.RingDot6.FillAlpha = 110;
        this.RingDot6.FillBlue = 255;
        this.RingDot6.FillGreen = 225;
        this.RingDot6.FillRed = 230;
        this.RingDot6.Height = 3f;
        this.RingDot6.IsFilled = true;
        this.RingDot6.StrokeWidth = 0f;
        this.RingDot6.Width = 3f;
        this.RingDot6.X = 34.55f;
        this.RingDot6.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.RingDot6.XUnits = global::Gum.Converters.GeneralUnitType.Percentage;
        this.RingDot6.Y = 97.55f;
        this.RingDot6.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.RingDot6.YUnits = global::Gum.Converters.GeneralUnitType.Percentage;

        this.RingDot7.FillAlpha = 110;
        this.RingDot7.FillBlue = 255;
        this.RingDot7.FillGreen = 225;
        this.RingDot7.FillRed = 230;
        this.RingDot7.Height = 3f;
        this.RingDot7.IsFilled = true;
        this.RingDot7.StrokeWidth = 0f;
        this.RingDot7.Width = 3f;
        this.RingDot7.X = 20.61f;
        this.RingDot7.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.RingDot7.XUnits = global::Gum.Converters.GeneralUnitType.Percentage;
        this.RingDot7.Y = 90.45f;
        this.RingDot7.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.RingDot7.YUnits = global::Gum.Converters.GeneralUnitType.Percentage;

        this.RingDot8.FillAlpha = 110;
        this.RingDot8.FillBlue = 255;
        this.RingDot8.FillGreen = 225;
        this.RingDot8.FillRed = 230;
        this.RingDot8.Height = 3f;
        this.RingDot8.IsFilled = true;
        this.RingDot8.StrokeWidth = 0f;
        this.RingDot8.Width = 3f;
        this.RingDot8.X = 9.55f;
        this.RingDot8.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.RingDot8.XUnits = global::Gum.Converters.GeneralUnitType.Percentage;
        this.RingDot8.Y = 79.39f;
        this.RingDot8.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.RingDot8.YUnits = global::Gum.Converters.GeneralUnitType.Percentage;

        this.RingDot9.FillAlpha = 110;
        this.RingDot9.FillBlue = 255;
        this.RingDot9.FillGreen = 225;
        this.RingDot9.FillRed = 230;
        this.RingDot9.Height = 3f;
        this.RingDot9.IsFilled = true;
        this.RingDot9.StrokeWidth = 0f;
        this.RingDot9.Width = 3f;
        this.RingDot9.X = 2.45f;
        this.RingDot9.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.RingDot9.XUnits = global::Gum.Converters.GeneralUnitType.Percentage;
        this.RingDot9.Y = 65.45f;
        this.RingDot9.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.RingDot9.YUnits = global::Gum.Converters.GeneralUnitType.Percentage;

        this.RingDot10.FillAlpha = 110;
        this.RingDot10.FillBlue = 255;
        this.RingDot10.FillGreen = 225;
        this.RingDot10.FillRed = 230;
        this.RingDot10.Height = 3f;
        this.RingDot10.IsFilled = true;
        this.RingDot10.StrokeWidth = 0f;
        this.RingDot10.Width = 3f;
        this.RingDot10.X = 0f;
        this.RingDot10.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.RingDot10.XUnits = global::Gum.Converters.GeneralUnitType.Percentage;
        this.RingDot10.Y = 50f;
        this.RingDot10.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.RingDot10.YUnits = global::Gum.Converters.GeneralUnitType.Percentage;

        this.RingDot11.FillAlpha = 110;
        this.RingDot11.FillBlue = 255;
        this.RingDot11.FillGreen = 225;
        this.RingDot11.FillRed = 230;
        this.RingDot11.Height = 3f;
        this.RingDot11.IsFilled = true;
        this.RingDot11.StrokeWidth = 0f;
        this.RingDot11.Width = 3f;
        this.RingDot11.X = 2.45f;
        this.RingDot11.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.RingDot11.XUnits = global::Gum.Converters.GeneralUnitType.Percentage;
        this.RingDot11.Y = 34.55f;
        this.RingDot11.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.RingDot11.YUnits = global::Gum.Converters.GeneralUnitType.Percentage;

        this.RingDot12.FillAlpha = 110;
        this.RingDot12.FillBlue = 255;
        this.RingDot12.FillGreen = 225;
        this.RingDot12.FillRed = 230;
        this.RingDot12.Height = 3f;
        this.RingDot12.IsFilled = true;
        this.RingDot12.StrokeWidth = 0f;
        this.RingDot12.Width = 3f;
        this.RingDot12.X = 9.55f;
        this.RingDot12.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.RingDot12.XUnits = global::Gum.Converters.GeneralUnitType.Percentage;
        this.RingDot12.Y = 20.61f;
        this.RingDot12.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.RingDot12.YUnits = global::Gum.Converters.GeneralUnitType.Percentage;

        this.RingDot13.FillAlpha = 110;
        this.RingDot13.FillBlue = 255;
        this.RingDot13.FillGreen = 225;
        this.RingDot13.FillRed = 230;
        this.RingDot13.Height = 3f;
        this.RingDot13.IsFilled = true;
        this.RingDot13.StrokeWidth = 0f;
        this.RingDot13.Width = 3f;
        this.RingDot13.X = 20.61f;
        this.RingDot13.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.RingDot13.XUnits = global::Gum.Converters.GeneralUnitType.Percentage;
        this.RingDot13.Y = 9.55f;
        this.RingDot13.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.RingDot13.YUnits = global::Gum.Converters.GeneralUnitType.Percentage;

        this.RingDot14.FillAlpha = 110;
        this.RingDot14.FillBlue = 255;
        this.RingDot14.FillGreen = 225;
        this.RingDot14.FillRed = 230;
        this.RingDot14.Height = 3f;
        this.RingDot14.IsFilled = true;
        this.RingDot14.StrokeWidth = 0f;
        this.RingDot14.Width = 3f;
        this.RingDot14.X = 34.55f;
        this.RingDot14.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.RingDot14.XUnits = global::Gum.Converters.GeneralUnitType.Percentage;
        this.RingDot14.Y = 2.45f;
        this.RingDot14.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.RingDot14.YUnits = global::Gum.Converters.GeneralUnitType.Percentage;

        this.RingDot15.FillAlpha = 110;
        this.RingDot15.FillBlue = 255;
        this.RingDot15.FillGreen = 225;
        this.RingDot15.FillRed = 230;
        this.RingDot15.Height = 3f;
        this.RingDot15.IsFilled = true;
        this.RingDot15.StrokeWidth = 0f;
        this.RingDot15.Width = 3f;
        this.RingDot15.X = 50f;
        this.RingDot15.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.RingDot15.XUnits = global::Gum.Converters.GeneralUnitType.Percentage;
        this.RingDot15.Y = 0f;
        this.RingDot15.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.RingDot15.YUnits = global::Gum.Converters.GeneralUnitType.Percentage;

        this.RingDot16.FillAlpha = 110;
        this.RingDot16.FillBlue = 255;
        this.RingDot16.FillGreen = 225;
        this.RingDot16.FillRed = 230;
        this.RingDot16.Height = 3f;
        this.RingDot16.IsFilled = true;
        this.RingDot16.StrokeWidth = 0f;
        this.RingDot16.Width = 3f;
        this.RingDot16.X = 65.45f;
        this.RingDot16.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.RingDot16.XUnits = global::Gum.Converters.GeneralUnitType.Percentage;
        this.RingDot16.Y = 2.45f;
        this.RingDot16.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.RingDot16.YUnits = global::Gum.Converters.GeneralUnitType.Percentage;

        this.RingDot17.FillAlpha = 110;
        this.RingDot17.FillBlue = 255;
        this.RingDot17.FillGreen = 225;
        this.RingDot17.FillRed = 230;
        this.RingDot17.Height = 3f;
        this.RingDot17.IsFilled = true;
        this.RingDot17.StrokeWidth = 0f;
        this.RingDot17.Width = 3f;
        this.RingDot17.X = 79.39f;
        this.RingDot17.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.RingDot17.XUnits = global::Gum.Converters.GeneralUnitType.Percentage;
        this.RingDot17.Y = 9.55f;
        this.RingDot17.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.RingDot17.YUnits = global::Gum.Converters.GeneralUnitType.Percentage;

        this.RingDot18.FillAlpha = 110;
        this.RingDot18.FillBlue = 255;
        this.RingDot18.FillGreen = 225;
        this.RingDot18.FillRed = 230;
        this.RingDot18.Height = 3f;
        this.RingDot18.IsFilled = true;
        this.RingDot18.StrokeWidth = 0f;
        this.RingDot18.Width = 3f;
        this.RingDot18.X = 90.45f;
        this.RingDot18.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.RingDot18.XUnits = global::Gum.Converters.GeneralUnitType.Percentage;
        this.RingDot18.Y = 20.61f;
        this.RingDot18.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.RingDot18.YUnits = global::Gum.Converters.GeneralUnitType.Percentage;

        this.RingDot19.FillAlpha = 110;
        this.RingDot19.FillBlue = 255;
        this.RingDot19.FillGreen = 225;
        this.RingDot19.FillRed = 230;
        this.RingDot19.Height = 3f;
        this.RingDot19.IsFilled = true;
        this.RingDot19.StrokeWidth = 0f;
        this.RingDot19.Width = 3f;
        this.RingDot19.X = 97.55f;
        this.RingDot19.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.RingDot19.XUnits = global::Gum.Converters.GeneralUnitType.Percentage;
        this.RingDot19.Y = 34.55f;
        this.RingDot19.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.RingDot19.YUnits = global::Gum.Converters.GeneralUnitType.Percentage;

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
