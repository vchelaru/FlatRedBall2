//Code for Controls/ButtonTab (Container)
using Gum;
using Gum.Converters;
using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using GumRuntime;
using RenderingLibrary.Graphics;
using System.Linq;
namespace IGB4.Components.Controls;
[global::Gum.DataTypes.GumElement("Controls/ButtonTab")]
partial class ButtonTab : global::Gum.Forms.Controls.Button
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
            var element = ObjectFinder.Self.GetRequiredElementSave("Controls/ButtonTab");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new ButtonTab(visual);
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(ButtonTab)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("Controls/ButtonTab", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public enum ButtonCategory
    {
        Enabled,
        Disabled,
        Highlighted,
        Pushed,
        HighlightedFocused,
        Focused,
        DisabledFocused,
    }

    private ButtonCategory? _buttonCategoryState;
    public ButtonCategory? ButtonCategoryState
    {
        get => _buttonCategoryState;
        set
        {
            _buttonCategoryState = value;
            var appliedDynamically = false;
            if(!appliedDynamically)
            {
                switch (value)
                {
                    case ButtonCategory.Enabled:
                        this.Background.Blue = 177;
                        this.Background.Green = 159;
                        this.Background.Red = 6;
                        this.FocusedIndicator.Visible = false;
                        this.TabText.Blue = 255;
                        this.TabText.Green = 255;
                        this.TabText.Red = 255;
                        break;
                    case ButtonCategory.Disabled:
                        this.Background.Blue = 80;
                        this.Background.Green = 70;
                        this.Background.Red = 70;
                        this.FocusedIndicator.Visible = false;
                        this.TabText.Blue = 130;
                        this.TabText.Green = 130;
                        this.TabText.Red = 130;
                        break;
                    case ButtonCategory.Highlighted:
                        this.Background.Blue = 193;
                        this.Background.Green = 180;
                        this.Background.Red = 74;
                        this.FocusedIndicator.Visible = false;
                        this.TabText.Blue = 255;
                        this.TabText.Green = 255;
                        this.TabText.Red = 255;
                        break;
                    case ButtonCategory.Pushed:
                        this.Background.Blue = 137;
                        this.Background.Green = 120;
                        this.Background.Red = 4;
                        this.FocusedIndicator.Visible = false;
                        this.TabText.Blue = 255;
                        this.TabText.Green = 255;
                        this.TabText.Red = 255;
                        break;
                    case ButtonCategory.HighlightedFocused:
                        this.Background.Blue = 193;
                        this.Background.Green = 180;
                        this.Background.Red = 74;
                        this.FocusedIndicator.Visible = true;
                        this.TabText.Blue = 255;
                        this.TabText.Green = 255;
                        this.TabText.Red = 255;
                        break;
                    case ButtonCategory.Focused:
                        this.Background.Blue = 177;
                        this.Background.Green = 159;
                        this.Background.Red = 6;
                        this.FocusedIndicator.Visible = true;
                        this.TabText.Blue = 255;
                        this.TabText.Green = 255;
                        this.TabText.Red = 255;
                        break;
                    case ButtonCategory.DisabledFocused:
                        this.Background.Blue = 80;
                        this.Background.Green = 70;
                        this.Background.Red = 70;
                        this.FocusedIndicator.Visible = true;
                        this.TabText.Blue = 130;
                        this.TabText.Green = 130;
                        this.TabText.Red = 130;
                        break;
                }
            }
        }
    }
    public NineSliceRuntime Background { get; protected set; }
    public TextRuntime TabText { get; protected set; }
    public NineSliceRuntime FocusedIndicator { get; protected set; }

    public string TabDisplayText
    {
        get => TabText.Text;
        set => TabText.Text = value;
    }

    public ButtonTab(InteractiveGue visual) : base(visual)
    {
        InitializeInstancesFromVisual();
        ReactToGeneratedVisual();
        CustomInitialize();
    }
    public ButtonTab() : base(new ContainerRuntime())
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
            this.Visual.Height = 32f;
            this.Visual.Width = 0f;
            this.Visual.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;
            this.Visual.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
            this.Visual.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;
            this.Visual.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Bottom;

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
        TabText = new global::Gum.GueDeriving.TextRuntime();
        TabText.ElementSave = ObjectFinder.Self.GetStandardElement("Text");
        if (TabText.ElementSave != null) TabText.AddStatesAndCategoriesRecursivelyToGue(TabText.ElementSave);
        if (TabText.ElementSave != null)
        {
            this.TabText.ExposeChildrenEvents = false;
            this.TabText.CustomFontFile = @"";
            this.TabText.DropshadowAlpha = 255;
            this.TabText.DropshadowBlue = 0;
            this.TabText.DropshadowBlur = 3f;
            this.TabText.DropshadowGreen = 0;
            this.TabText.DropshadowOffsetX = 0f;
            this.TabText.DropshadowOffsetY = 3f;
            this.TabText.DropshadowRed = 0;
            this.TabText.Font = @"Fonts/LiberationSans-Regular.ttf";
            this.TabText.FontScale = 1f;
            this.TabText.FontSize = 18;
            this.TabText.HasDropshadow = false;
            this.TabText.Height = 50f;
            this.TabText.HeightUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
            this.TabText.IsBold = false;
            this.TabText.IsItalic = false;
            this.TabText.LineHeightMultiplier = 1f;
            this.TabText.OutlineThickness = 0;
            this.TabText.Text = @"Hello";
            this.TabText.UseCustomFont = false;
            this.TabText.UseFontSmoothing = true;
            this.TabText.Width = 100f;
            this.TabText.WidthUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
        }
        TabText.AfterFullCreation();
        TabText.Tag = this.Visual.ElementSave?.GetInstance("TabText");
        TabText.ElementGueContainingThis = this.Visual;
        TabText.Name = "TabText";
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
        TabText = this.Visual?.GetGraphicalUiElementByName("TabText") as global::Gum.GueDeriving.TextRuntime;
        FocusedIndicator = this.Visual?.GetGraphicalUiElementByName("FocusedIndicator") as global::Gum.GueDeriving.NineSliceRuntime;
    }
    protected virtual global::Gum.DataTypes.ElementSave GetGumElementSave() => global::Gum.Managers.ObjectFinder.Self.GetElementSave("Controls/ButtonTab");
    protected virtual void AssignParents()
    {
        this.Visual.AddChild(this.Background);
        Background.AddChild(TabText);
        Background.AddChild(FocusedIndicator);
    }
    protected virtual void ApplyDefaultVariables()
    {
        this.Background.Blue = 177;
        this.Background.Green = 159;
        this.Background.Height = 0f;
        this.Background.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.Background.Red = 6;
        this.Background.SourceFileName = @"UISpriteSheet.png";
        this.Background.TextureAddress = global::Gum.Managers.TextureAddress.Custom;
        this.Background.TextureHeight = 24;
        this.Background.TextureLeft = 72;
        this.Background.TextureTop = 48;
        this.Background.TextureWidth = 24;
        this.Background.Width = 32f;
        this.Background.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;
        this.Background.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.Background.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;
        this.Background.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.Background.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;

        this.TabText.Blue = 255;
        this.TabText.CustomFontFile = @"";
        this.TabText.Font = @"Fonts/LiberationSans-Regular.ttf";
        this.TabText.FontScale = 1f;
        this.TabText.FontSize = 14;
        this.TabText.Green = 255;
        this.TabText.Height = 0f;
        this.TabText.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        ((TextRuntime)this.TabText).HorizontalAlignment = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.TabText.IsBold = true;
        this.TabText.IsItalic = false;
        this.TabText.LineHeightMultiplier = 1f;
        this.TabText.Red = 255;
        this.TabText.Text = @"Tab 1";
        this.TabText.UseCustomFont = false;
        ((TextRuntime)this.TabText).VerticalAlignment = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.TabText.Width = 0f;
        this.TabText.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;
        this.TabText.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.TabText.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;
        this.TabText.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.TabText.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;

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
        this.FocusedIndicator.Width = -8f;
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
