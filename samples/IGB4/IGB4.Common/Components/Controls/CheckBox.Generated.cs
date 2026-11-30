//Code for Controls/CheckBox (Container)
using Gum;
using Gum.Converters;
using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using GumRuntime;
using IGB4.Components.Elements;
using RenderingLibrary.Graphics;
using System.Linq;
namespace IGB4.Components.Controls;
[global::Gum.DataTypes.GumElement("Controls/CheckBox", FormsType = typeof(global::Gum.Forms.Controls.CheckBox))]
partial class CheckBox : global::Gum.Forms.Controls.CheckBox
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
            var element = ObjectFinder.Self.GetRequiredElementSave("Controls/CheckBox");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new CheckBox(visual);
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(CheckBox)] = template;
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(global::Gum.Forms.Controls.CheckBox)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("Controls/CheckBox", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public enum CheckBoxCategory
    {
        EnabledOn,
        EnabledOff,
        EnabledIndeterminate,
        DisabledOn,
        DisabledOff,
        DisabledIndeterminate,
        HighlightedOn,
        HighlightedOff,
        HighlightedIndeterminate,
        PushedOn,
        PushedOff,
        PushedIndeterminate,
        FocusedOn,
        FocusedOff,
        FocusedIndeterminate,
        HighlightedFocusedOn,
        HighlightedFocusedOff,
        HighlightedFocusedIndeterminate,
        DisabledFocusedOn,
        DisabledFocusedOff,
        DisabledFocusedIndeterminate,
    }

    private CheckBoxCategory? _checkBoxCategoryState;
    public CheckBoxCategory? CheckBoxCategoryState
    {
        get => _checkBoxCategoryState;
        set
        {
            _checkBoxCategoryState = value;
            var appliedDynamically = false;
            if(!appliedDynamically)
            {
                switch (value)
                {
                    case CheckBoxCategory.EnabledOn:
                        this.CheckBoxBackground.Blue = 177;
                        this.CheckBoxBackground.Green = 159;
                        this.CheckBoxBackground.Red = 6;
                        this.FocusedIndicator.Visible = false;
                        this.InnerCheck.ColorCategoryState = IGB4.Components.Elements.Icon.ColorCategory.White;
                        this.InnerCheck.IconCategoryState = IGB4.Components.Elements.Icon.IconCategory.Check;
                        this.InnerCheck.Visual.Visible = true;
                        this.TextInstance.Blue = 255;
                        this.TextInstance.Green = 255;
                        this.TextInstance.Red = 255;
                        break;
                    case CheckBoxCategory.EnabledOff:
                        this.CheckBoxBackground.Blue = 177;
                        this.CheckBoxBackground.Green = 159;
                        this.CheckBoxBackground.Red = 6;
                        this.FocusedIndicator.Visible = false;
                        this.InnerCheck.ColorCategoryState = IGB4.Components.Elements.Icon.ColorCategory.White;
                        this.InnerCheck.IconCategoryState = IGB4.Components.Elements.Icon.IconCategory.Check;
                        this.InnerCheck.Visual.Visible = false;
                        this.TextInstance.Blue = 255;
                        this.TextInstance.Green = 255;
                        this.TextInstance.Red = 255;
                        break;
                    case CheckBoxCategory.EnabledIndeterminate:
                        this.CheckBoxBackground.Blue = 177;
                        this.CheckBoxBackground.Green = 159;
                        this.CheckBoxBackground.Red = 6;
                        this.FocusedIndicator.Visible = false;
                        this.InnerCheck.ColorCategoryState = IGB4.Components.Elements.Icon.ColorCategory.White;
                        this.InnerCheck.IconCategoryState = IGB4.Components.Elements.Icon.IconCategory.Dash;
                        this.InnerCheck.Visual.Visible = true;
                        this.TextInstance.Blue = 255;
                        this.TextInstance.Green = 255;
                        this.TextInstance.Red = 255;
                        break;
                    case CheckBoxCategory.DisabledOn:
                        this.CheckBoxBackground.Blue = 80;
                        this.CheckBoxBackground.Green = 70;
                        this.CheckBoxBackground.Red = 70;
                        this.FocusedIndicator.Visible = false;
                        this.InnerCheck.ColorCategoryState = IGB4.Components.Elements.Icon.ColorCategory.Gray;
                        this.InnerCheck.IconCategoryState = IGB4.Components.Elements.Icon.IconCategory.Check;
                        this.InnerCheck.Visual.Visible = true;
                        this.TextInstance.Blue = 130;
                        this.TextInstance.Green = 130;
                        this.TextInstance.Red = 130;
                        break;
                    case CheckBoxCategory.DisabledOff:
                        this.CheckBoxBackground.Blue = 80;
                        this.CheckBoxBackground.Green = 70;
                        this.CheckBoxBackground.Red = 70;
                        this.FocusedIndicator.Visible = false;
                        this.InnerCheck.ColorCategoryState = IGB4.Components.Elements.Icon.ColorCategory.White;
                        this.InnerCheck.IconCategoryState = IGB4.Components.Elements.Icon.IconCategory.Check;
                        this.InnerCheck.Visual.Visible = false;
                        this.TextInstance.Blue = 130;
                        this.TextInstance.Green = 130;
                        this.TextInstance.Red = 130;
                        break;
                    case CheckBoxCategory.DisabledIndeterminate:
                        this.CheckBoxBackground.Blue = 80;
                        this.CheckBoxBackground.Green = 70;
                        this.CheckBoxBackground.Red = 70;
                        this.FocusedIndicator.Visible = false;
                        this.InnerCheck.ColorCategoryState = IGB4.Components.Elements.Icon.ColorCategory.Gray;
                        this.InnerCheck.IconCategoryState = IGB4.Components.Elements.Icon.IconCategory.Dash;
                        this.InnerCheck.Visual.Visible = true;
                        this.TextInstance.Blue = 130;
                        this.TextInstance.Green = 130;
                        this.TextInstance.Red = 130;
                        break;
                    case CheckBoxCategory.HighlightedOn:
                        this.CheckBoxBackground.Blue = 193;
                        this.CheckBoxBackground.Green = 180;
                        this.CheckBoxBackground.Red = 74;
                        this.FocusedIndicator.Visible = false;
                        this.InnerCheck.ColorCategoryState = IGB4.Components.Elements.Icon.ColorCategory.White;
                        this.InnerCheck.IconCategoryState = IGB4.Components.Elements.Icon.IconCategory.Check;
                        this.InnerCheck.Visual.Visible = true;
                        this.TextInstance.Blue = 255;
                        this.TextInstance.Green = 255;
                        this.TextInstance.Red = 255;
                        break;
                    case CheckBoxCategory.HighlightedOff:
                        this.CheckBoxBackground.Blue = 193;
                        this.CheckBoxBackground.Green = 180;
                        this.CheckBoxBackground.Red = 74;
                        this.FocusedIndicator.Visible = false;
                        this.InnerCheck.ColorCategoryState = IGB4.Components.Elements.Icon.ColorCategory.White;
                        this.InnerCheck.IconCategoryState = IGB4.Components.Elements.Icon.IconCategory.Check;
                        this.InnerCheck.Visual.Visible = false;
                        this.TextInstance.Blue = 255;
                        this.TextInstance.Green = 255;
                        this.TextInstance.Red = 255;
                        break;
                    case CheckBoxCategory.HighlightedIndeterminate:
                        this.CheckBoxBackground.Blue = 193;
                        this.CheckBoxBackground.Green = 180;
                        this.CheckBoxBackground.Red = 74;
                        this.FocusedIndicator.Visible = false;
                        this.InnerCheck.ColorCategoryState = IGB4.Components.Elements.Icon.ColorCategory.White;
                        this.InnerCheck.IconCategoryState = IGB4.Components.Elements.Icon.IconCategory.Dash;
                        this.InnerCheck.Visual.Visible = true;
                        this.TextInstance.Blue = 255;
                        this.TextInstance.Green = 255;
                        this.TextInstance.Red = 255;
                        break;
                    case CheckBoxCategory.PushedOn:
                        this.CheckBoxBackground.Blue = 137;
                        this.CheckBoxBackground.Green = 120;
                        this.CheckBoxBackground.Red = 4;
                        this.FocusedIndicator.Visible = false;
                        this.InnerCheck.ColorCategoryState = IGB4.Components.Elements.Icon.ColorCategory.White;
                        this.InnerCheck.IconCategoryState = IGB4.Components.Elements.Icon.IconCategory.Check;
                        this.InnerCheck.Visual.Visible = true;
                        this.TextInstance.Blue = 255;
                        this.TextInstance.Green = 255;
                        this.TextInstance.Red = 255;
                        break;
                    case CheckBoxCategory.PushedOff:
                        this.CheckBoxBackground.Blue = 137;
                        this.CheckBoxBackground.Green = 120;
                        this.CheckBoxBackground.Red = 4;
                        this.FocusedIndicator.Visible = false;
                        this.InnerCheck.ColorCategoryState = IGB4.Components.Elements.Icon.ColorCategory.White;
                        this.InnerCheck.IconCategoryState = IGB4.Components.Elements.Icon.IconCategory.Check;
                        this.InnerCheck.Visual.Visible = false;
                        this.TextInstance.Blue = 255;
                        this.TextInstance.Green = 255;
                        this.TextInstance.Red = 255;
                        break;
                    case CheckBoxCategory.PushedIndeterminate:
                        this.CheckBoxBackground.Blue = 137;
                        this.CheckBoxBackground.Green = 120;
                        this.CheckBoxBackground.Red = 4;
                        this.FocusedIndicator.Visible = false;
                        this.InnerCheck.ColorCategoryState = IGB4.Components.Elements.Icon.ColorCategory.White;
                        this.InnerCheck.IconCategoryState = IGB4.Components.Elements.Icon.IconCategory.Dash;
                        this.InnerCheck.Visual.Visible = true;
                        this.TextInstance.Blue = 255;
                        this.TextInstance.Green = 255;
                        this.TextInstance.Red = 255;
                        break;
                    case CheckBoxCategory.FocusedOn:
                        this.CheckBoxBackground.Blue = 177;
                        this.CheckBoxBackground.Green = 159;
                        this.CheckBoxBackground.Red = 6;
                        this.FocusedIndicator.Visible = true;
                        this.InnerCheck.ColorCategoryState = IGB4.Components.Elements.Icon.ColorCategory.White;
                        this.InnerCheck.IconCategoryState = IGB4.Components.Elements.Icon.IconCategory.Check;
                        this.InnerCheck.Visual.Visible = true;
                        this.TextInstance.Blue = 255;
                        this.TextInstance.Green = 255;
                        this.TextInstance.Red = 255;
                        break;
                    case CheckBoxCategory.FocusedOff:
                        this.CheckBoxBackground.Blue = 177;
                        this.CheckBoxBackground.Green = 159;
                        this.CheckBoxBackground.Red = 6;
                        this.FocusedIndicator.Visible = true;
                        this.InnerCheck.ColorCategoryState = IGB4.Components.Elements.Icon.ColorCategory.White;
                        this.InnerCheck.IconCategoryState = IGB4.Components.Elements.Icon.IconCategory.Check;
                        this.InnerCheck.Visual.Visible = false;
                        this.TextInstance.Blue = 255;
                        this.TextInstance.Green = 255;
                        this.TextInstance.Red = 255;
                        break;
                    case CheckBoxCategory.FocusedIndeterminate:
                        this.CheckBoxBackground.Blue = 177;
                        this.CheckBoxBackground.Green = 159;
                        this.CheckBoxBackground.Red = 6;
                        this.FocusedIndicator.Visible = true;
                        this.InnerCheck.ColorCategoryState = IGB4.Components.Elements.Icon.ColorCategory.White;
                        this.InnerCheck.IconCategoryState = IGB4.Components.Elements.Icon.IconCategory.Dash;
                        this.InnerCheck.Visual.Visible = true;
                        this.TextInstance.Blue = 255;
                        this.TextInstance.Green = 255;
                        this.TextInstance.Red = 255;
                        break;
                    case CheckBoxCategory.HighlightedFocusedOn:
                        this.CheckBoxBackground.Blue = 193;
                        this.CheckBoxBackground.Green = 180;
                        this.CheckBoxBackground.Red = 74;
                        this.FocusedIndicator.Visible = true;
                        this.InnerCheck.ColorCategoryState = IGB4.Components.Elements.Icon.ColorCategory.White;
                        this.InnerCheck.IconCategoryState = IGB4.Components.Elements.Icon.IconCategory.Check;
                        this.InnerCheck.Visual.Visible = true;
                        this.TextInstance.Blue = 255;
                        this.TextInstance.Green = 255;
                        this.TextInstance.Red = 255;
                        break;
                    case CheckBoxCategory.HighlightedFocusedOff:
                        this.CheckBoxBackground.Blue = 193;
                        this.CheckBoxBackground.Green = 180;
                        this.CheckBoxBackground.Red = 74;
                        this.FocusedIndicator.Visible = true;
                        this.InnerCheck.ColorCategoryState = IGB4.Components.Elements.Icon.ColorCategory.White;
                        this.InnerCheck.IconCategoryState = IGB4.Components.Elements.Icon.IconCategory.Check;
                        this.InnerCheck.Visual.Visible = false;
                        this.TextInstance.Blue = 255;
                        this.TextInstance.Green = 255;
                        this.TextInstance.Red = 255;
                        break;
                    case CheckBoxCategory.HighlightedFocusedIndeterminate:
                        this.CheckBoxBackground.Blue = 193;
                        this.CheckBoxBackground.Green = 180;
                        this.CheckBoxBackground.Red = 74;
                        this.FocusedIndicator.Visible = true;
                        this.InnerCheck.ColorCategoryState = IGB4.Components.Elements.Icon.ColorCategory.White;
                        this.InnerCheck.IconCategoryState = IGB4.Components.Elements.Icon.IconCategory.Dash;
                        this.InnerCheck.Visual.Visible = true;
                        this.TextInstance.Blue = 255;
                        this.TextInstance.Green = 255;
                        this.TextInstance.Red = 255;
                        break;
                    case CheckBoxCategory.DisabledFocusedOn:
                        this.CheckBoxBackground.Blue = 80;
                        this.CheckBoxBackground.Green = 70;
                        this.CheckBoxBackground.Red = 70;
                        this.FocusedIndicator.Visible = true;
                        this.InnerCheck.ColorCategoryState = IGB4.Components.Elements.Icon.ColorCategory.Gray;
                        this.InnerCheck.IconCategoryState = IGB4.Components.Elements.Icon.IconCategory.Check;
                        this.InnerCheck.Visual.Visible = true;
                        this.TextInstance.Blue = 130;
                        this.TextInstance.Green = 130;
                        this.TextInstance.Red = 130;
                        break;
                    case CheckBoxCategory.DisabledFocusedOff:
                        this.CheckBoxBackground.Blue = 80;
                        this.CheckBoxBackground.Green = 70;
                        this.CheckBoxBackground.Red = 70;
                        this.FocusedIndicator.Visible = true;
                        this.InnerCheck.ColorCategoryState = IGB4.Components.Elements.Icon.ColorCategory.White;
                        this.InnerCheck.IconCategoryState = IGB4.Components.Elements.Icon.IconCategory.Check;
                        this.InnerCheck.Visual.Visible = false;
                        this.TextInstance.Blue = 130;
                        this.TextInstance.Green = 130;
                        this.TextInstance.Red = 130;
                        break;
                    case CheckBoxCategory.DisabledFocusedIndeterminate:
                        this.CheckBoxBackground.Blue = 80;
                        this.CheckBoxBackground.Green = 70;
                        this.CheckBoxBackground.Red = 70;
                        this.FocusedIndicator.Visible = true;
                        this.InnerCheck.ColorCategoryState = IGB4.Components.Elements.Icon.ColorCategory.Gray;
                        this.InnerCheck.IconCategoryState = IGB4.Components.Elements.Icon.IconCategory.Dash;
                        this.InnerCheck.Visual.Visible = true;
                        this.TextInstance.Blue = 130;
                        this.TextInstance.Green = 130;
                        this.TextInstance.Red = 130;
                        break;
                }
            }
        }
    }
    public NineSliceRuntime CheckBoxBackground { get; protected set; }
    public TextRuntime TextInstance { get; protected set; }
    public Icon InnerCheck { get; protected set; }
    public NineSliceRuntime FocusedIndicator { get; protected set; }


    public CheckBox(InteractiveGue visual) : base(visual)
    {
        InitializeInstancesFromVisual();
        ReactToGeneratedVisual();
        CustomInitialize();
    }
    public CheckBox() : base(new ContainerRuntime())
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
            this.Visual.Height = 24f;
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
        CheckBoxBackground = new global::Gum.GueDeriving.NineSliceRuntime();
        CheckBoxBackground.ElementSave = ObjectFinder.Self.GetStandardElement("NineSlice");
        if (CheckBoxBackground.ElementSave != null) CheckBoxBackground.AddStatesAndCategoriesRecursivelyToGue(CheckBoxBackground.ElementSave);
        if (CheckBoxBackground.ElementSave != null)
        {
            this.CheckBoxBackground.Animate = false;
            this.CheckBoxBackground.Blend = global::Gum.RenderingLibrary.Blend.Normal;
            this.CheckBoxBackground.Height = 64f;
            this.CheckBoxBackground.SourceFileName = @"";
            this.CheckBoxBackground.Width = 64f;
        }
        CheckBoxBackground.AfterFullCreation();
        CheckBoxBackground.Tag = this.Visual.ElementSave?.GetInstance("CheckBoxBackground");
        CheckBoxBackground.ElementGueContainingThis = this.Visual;
        CheckBoxBackground.Name = "CheckBoxBackground";
        TextInstance = new global::Gum.GueDeriving.TextRuntime();
        TextInstance.ElementSave = ObjectFinder.Self.GetStandardElement("Text");
        if (TextInstance.ElementSave != null) TextInstance.AddStatesAndCategoriesRecursivelyToGue(TextInstance.ElementSave);
        if (TextInstance.ElementSave != null)
        {
            this.TextInstance.ExposeChildrenEvents = false;
            this.TextInstance.CustomFontFile = @"";
            this.TextInstance.DropshadowAlpha = 255;
            this.TextInstance.DropshadowBlue = 0;
            this.TextInstance.DropshadowBlur = 3f;
            this.TextInstance.DropshadowGreen = 0;
            this.TextInstance.DropshadowOffsetX = 0f;
            this.TextInstance.DropshadowOffsetY = 3f;
            this.TextInstance.DropshadowRed = 0;
            this.TextInstance.Font = @"Fonts/LiberationSans-Regular.ttf";
            this.TextInstance.FontScale = 1f;
            this.TextInstance.FontSize = 18;
            this.TextInstance.HasDropshadow = false;
            this.TextInstance.Height = 50f;
            this.TextInstance.HeightUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
            this.TextInstance.IsBold = false;
            this.TextInstance.IsItalic = false;
            this.TextInstance.LineHeightMultiplier = 1f;
            this.TextInstance.OutlineThickness = 0;
            this.TextInstance.Text = @"Hello";
            this.TextInstance.UseCustomFont = false;
            this.TextInstance.UseFontSmoothing = true;
            this.TextInstance.Width = 100f;
            this.TextInstance.WidthUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
        }
        TextInstance.AfterFullCreation();
        TextInstance.Tag = this.Visual.ElementSave?.GetInstance("TextInstance");
        TextInstance.ElementGueContainingThis = this.Visual;
        TextInstance.Name = "TextInstance";
        InnerCheck = new IGB4.Components.Elements.Icon();
        InnerCheck.Visual.Tag = this.Visual.ElementSave?.GetInstance("InnerCheck");
        InnerCheck.Visual.ElementGueContainingThis = this.Visual;
        InnerCheck.Name = "InnerCheck";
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
        CheckBoxBackground = this.Visual?.GetGraphicalUiElementByName("CheckBoxBackground") as global::Gum.GueDeriving.NineSliceRuntime;
        TextInstance = this.Visual?.GetGraphicalUiElementByName("TextInstance") as global::Gum.GueDeriving.TextRuntime;
        InnerCheck = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<Icon>(this.Visual,"InnerCheck");
        FocusedIndicator = this.Visual?.GetGraphicalUiElementByName("FocusedIndicator") as global::Gum.GueDeriving.NineSliceRuntime;
    }
    protected virtual global::Gum.DataTypes.ElementSave GetGumElementSave() => global::Gum.Managers.ObjectFinder.Self.GetElementSave("Controls/CheckBox");
    protected virtual void AssignParents()
    {
        this.Visual.AddChild(this.CheckBoxBackground);
        this.Visual.AddChild(this.TextInstance);
        CheckBoxBackground.AddChild(InnerCheck.Visual);
        this.Visual.AddChild(this.FocusedIndicator);
    }
    protected virtual void ApplyDefaultVariables()
    {
        this.CheckBoxBackground.Blue = 177;
        this.CheckBoxBackground.Green = 159;
        this.CheckBoxBackground.Height = 24f;
        this.CheckBoxBackground.HeightUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
        this.CheckBoxBackground.Red = 6;
        this.CheckBoxBackground.SourceFileName = @"UISpriteSheet.png";
        this.CheckBoxBackground.TextureAddress = global::Gum.Managers.TextureAddress.Custom;
        this.CheckBoxBackground.TextureHeight = 24;
        this.CheckBoxBackground.TextureLeft = 24;
        this.CheckBoxBackground.TextureTop = 48;
        this.CheckBoxBackground.TextureWidth = 24;
        this.CheckBoxBackground.Width = 24f;
        this.CheckBoxBackground.WidthUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
        this.CheckBoxBackground.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Left;
        this.CheckBoxBackground.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
        this.CheckBoxBackground.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.CheckBoxBackground.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;

        this.TextInstance.Blue = 255;
        this.TextInstance.CustomFontFile = @"";
        this.TextInstance.Font = @"Fonts/LiberationSans-Regular.ttf";
        this.TextInstance.FontScale = 1f;
        this.TextInstance.FontSize = 14;
        this.TextInstance.Green = 255;
        this.TextInstance.Height = 0f;
        this.TextInstance.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;
        ((TextRuntime)this.TextInstance).HorizontalAlignment = global::RenderingLibrary.Graphics.HorizontalAlignment.Left;
        this.TextInstance.IsBold = false;
        this.TextInstance.IsItalic = false;
        this.TextInstance.LineHeightMultiplier = 1f;
        this.TextInstance.Red = 255;
        this.TextInstance.Text = @"Label";
        this.TextInstance.UseCustomFont = false;
        ((TextRuntime)this.TextInstance).VerticalAlignment = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.TextInstance.Width = -28f;
        this.TextInstance.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.TextInstance.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Right;
        this.TextInstance.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromLarge;
        this.TextInstance.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.TextInstance.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;

        this.InnerCheck.ColorCategoryState = IGB4.Components.Elements.Icon.ColorCategory.White;
        this.InnerCheck.IconCategoryState = IGB4.Components.Elements.Icon.IconCategory.Check;
        this.InnerCheck.Visual.Height = 0f;
        this.InnerCheck.Visual.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.InnerCheck.Visual.Width = 0f;
        this.InnerCheck.Visual.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;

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

        this.IsChecked = false;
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
