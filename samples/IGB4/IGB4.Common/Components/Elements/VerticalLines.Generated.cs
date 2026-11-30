//Code for Elements/VerticalLines (Container)
using Gum;
using Gum.Converters;
using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using GumRuntime;
using RenderingLibrary.Graphics;
using System.Linq;
namespace IGB4.Components.Elements;
[global::Gum.DataTypes.GumElement("Elements/VerticalLines")]
partial class VerticalLines : global::Gum.Forms.Controls.FrameworkElement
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
            var element = ObjectFinder.Self.GetRequiredElementSave("Elements/VerticalLines");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new VerticalLines(visual);
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(VerticalLines)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("Elements/VerticalLines", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public enum ColorCategory
    {
        Black,
        DarkGray,
        Gray,
        LightGray,
        White,
        PrimaryDark,
        Primary,
        PrimaryLight,
        Success,
        Warning,
        Danger,
        Accent,
    }

    private ColorCategory? _colorCategoryState;
    public ColorCategory? ColorCategoryState
    {
        get => _colorCategoryState;
        set
        {
            _colorCategoryState = value;
            var appliedDynamically = false;
            if(!appliedDynamically)
            {
                switch (value)
                {
                    case ColorCategory.Black:
                        this.LinesSprite.Blue = 0;
                        this.LinesSprite.Green = 0;
                        this.LinesSprite.Red = 0;
                        break;
                    case ColorCategory.DarkGray:
                        this.LinesSprite.Blue = 80;
                        this.LinesSprite.Green = 70;
                        this.LinesSprite.Red = 70;
                        break;
                    case ColorCategory.Gray:
                        this.LinesSprite.Blue = 130;
                        this.LinesSprite.Green = 130;
                        this.LinesSprite.Red = 130;
                        break;
                    case ColorCategory.LightGray:
                        this.LinesSprite.Blue = 170;
                        this.LinesSprite.Green = 170;
                        this.LinesSprite.Red = 170;
                        break;
                    case ColorCategory.White:
                        this.LinesSprite.Blue = 255;
                        this.LinesSprite.Green = 255;
                        this.LinesSprite.Red = 255;
                        break;
                    case ColorCategory.PrimaryDark:
                        this.LinesSprite.Blue = 137;
                        this.LinesSprite.Green = 120;
                        this.LinesSprite.Red = 4;
                        break;
                    case ColorCategory.Primary:
                        this.LinesSprite.Blue = 177;
                        this.LinesSprite.Green = 159;
                        this.LinesSprite.Red = 6;
                        break;
                    case ColorCategory.PrimaryLight:
                        this.LinesSprite.Blue = 193;
                        this.LinesSprite.Green = 180;
                        this.LinesSprite.Red = 74;
                        break;
                    case ColorCategory.Success:
                        this.LinesSprite.Blue = 48;
                        this.LinesSprite.Green = 167;
                        this.LinesSprite.Red = 62;
                        break;
                    case ColorCategory.Warning:
                        this.LinesSprite.Blue = 25;
                        this.LinesSprite.Green = 171;
                        this.LinesSprite.Red = 232;
                        break;
                    case ColorCategory.Danger:
                        this.LinesSprite.Blue = 41;
                        this.LinesSprite.Green = 18;
                        this.LinesSprite.Red = 212;
                        break;
                    case ColorCategory.Accent:
                        this.LinesSprite.Blue = 138;
                        this.LinesSprite.Green = 48;
                        this.LinesSprite.Red = 140;
                        break;
                }
            }
        }
    }
    public SpriteRuntime LinesSprite { get; protected set; }

    public int LineAlpha
    {
        get => LinesSprite.Alpha;
        set => LinesSprite.Alpha = value;
    }

    public VerticalLines(InteractiveGue visual) : base(visual)
    {
        InitializeInstancesFromVisual();
        ReactToGeneratedVisual();
        CustomInitialize();
    }
    public VerticalLines() : base(new ContainerRuntime())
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
            this.Visual.ClipsChildren = true;
            this.Visual.Height = 16f;
            this.Visual.Width = 128f;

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
        LinesSprite = new global::Gum.GueDeriving.SpriteRuntime();
        LinesSprite.ElementSave = ObjectFinder.Self.GetStandardElement("Sprite");
        if (LinesSprite.ElementSave != null) LinesSprite.AddStatesAndCategoriesRecursivelyToGue(LinesSprite.ElementSave);
        if (LinesSprite.ElementSave != null)
        {
            this.LinesSprite.Animate = false;
            this.LinesSprite.Blend = global::Gum.RenderingLibrary.Blend.Normal;
            this.LinesSprite.SourceFileName = @"";
        }
        LinesSprite.AfterFullCreation();
        LinesSprite.Tag = this.Visual.ElementSave?.GetInstance("LinesSprite");
        LinesSprite.ElementGueContainingThis = this.Visual;
        LinesSprite.Name = "LinesSprite";
    }
    protected virtual void InitializeInstancesFromVisual()
    {
        LinesSprite = this.Visual?.GetGraphicalUiElementByName("LinesSprite") as global::Gum.GueDeriving.SpriteRuntime;
    }
    protected virtual global::Gum.DataTypes.ElementSave GetGumElementSave() => global::Gum.Managers.ObjectFinder.Self.GetElementSave("Elements/VerticalLines");
    protected virtual void AssignParents()
    {
        this.Visual.AddChild(this.LinesSprite);
    }
    protected virtual void ApplyDefaultVariables()
    {
        this.LinesSprite.SourceFileName = @"UISpriteSheet.png";
        this.LinesSprite.TextureAddress = global::Gum.Managers.TextureAddress.Custom;
        this.LinesSprite.TextureHeight = 32;
        this.LinesSprite.TextureLeft = 0;
        this.LinesSprite.TextureTop = 960;
        this.LinesSprite.TextureWidth = 1024;
        this.LinesSprite.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Left;
        this.LinesSprite.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.LinesSprite.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;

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
