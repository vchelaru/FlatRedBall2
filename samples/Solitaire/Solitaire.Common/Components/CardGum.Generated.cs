//Code for CardGum (Container)
using Gum;
using Gum.Converters;
using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using GumRuntime;
using RenderingLibrary.Graphics;
using System.Linq;
namespace Solitaire.Components;
[global::Gum.DataTypes.GumElement("CardGum")]
partial class CardGum : global::Gum.Forms.Controls.FrameworkElement
{
    #if UNITY_5_3_OR_NEWER && !GUM_NO_UNITY_ENGINE
    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    #else
    [System.Runtime.CompilerServices.ModuleInitializer]
    #endif
    public static void RegisterRuntimeType()
    {
        var template = new global::Gum.Forms.VisualTemplate((vm, createForms) =>
        {
            var visual = new global::Gum.GueDeriving.ContainerRuntime();
            var element = ObjectFinder.Self.GetRequiredElementSave("CardGum");
            element.SetGraphicalUiElement(visual, RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new CardGum(visual);
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(CardGum)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("CardGum", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public enum Suit
    {
        Spades,
        Hearts,
        Clubs,
        Diamonds,
    }
    public enum Rank
    {
        Ace,
        _2,
        _3,
        _4,
        _5,
        _6,
        _7,
        _8,
        _9,
        _10,
        Jack,
        Queen,
        King,
    }
    public enum Facing
    {
        Up,
        Down,
    }

    Suit? _suitState;
    public Suit? SuitState
    {
        get => _suitState;
        set
        {
            _suitState = value;
            if(value != null)
            {
                if(Visual.Categories.ContainsKey("Suit"))
                {
                    var category = Visual.Categories["Suit"];
                    var state = category.States.Find(item => item.Name == value.ToString());
                    this.Visual.ApplyState(state);
                }
                else
                {
                    var category = ((global::Gum.DataTypes.ElementSave)this.Visual.Tag).Categories.FirstOrDefault(item => item.Name == "Suit");
                    var state = category.States.Find(item => item.Name == value.ToString());
                    this.Visual.ApplyState(state);
                }
            }
        }
    }

    Rank? _rankState;
    public Rank? RankState
    {
        get => _rankState;
        set
        {
            _rankState = value;
            if(value != null)
            {
                if(Visual.Categories.ContainsKey("Rank"))
                {
                    var category = Visual.Categories["Rank"];
                    var state = category.States.Find(item => item.Name == value.ToString());
                    this.Visual.ApplyState(state);
                }
                else
                {
                    var category = ((global::Gum.DataTypes.ElementSave)this.Visual.Tag).Categories.FirstOrDefault(item => item.Name == "Rank");
                    var state = category.States.Find(item => item.Name == value.ToString());
                    this.Visual.ApplyState(state);
                }
            }
        }
    }

    Facing? _facingState;
    public Facing? FacingState
    {
        get => _facingState;
        set
        {
            _facingState = value;
            if(value != null)
            {
                if(Visual.Categories.ContainsKey("Facing"))
                {
                    var category = Visual.Categories["Facing"];
                    var state = category.States.Find(item => item.Name == value.ToString());
                    this.Visual.ApplyState(state);
                }
                else
                {
                    var category = ((global::Gum.DataTypes.ElementSave)this.Visual.Tag).Categories.FirstOrDefault(item => item.Name == "Facing");
                    var state = category.States.Find(item => item.Name == value.ToString());
                    this.Visual.ApplyState(state);
                }
            }
        }
    }
    public RoundedRectangleRuntime Background { get; protected set; }
    public RoundedRectangleRuntime Border { get; protected set; }
    public TextRuntime RankText1 { get; protected set; }
    public TextRuntime RankText2 { get; protected set; }
    public SpriteRuntime SuitIcon { get; protected set; }
    public RoundedRectangleRuntime Back { get; protected set; }
    public RoundedRectangleRuntime BackOuterBorder { get; protected set; }
    public RoundedRectangleRuntime BackInnerBorder { get; protected set; }

    public CardGum(InteractiveGue visual) : base(visual)
    {
    }
    public CardGum()
    {



    }
    protected override void ReactToVisualChanged()
    {
        base.ReactToVisualChanged();
        Background = this.Visual?.GetGraphicalUiElementByName("Background") as global::Gum.GueDeriving.RoundedRectangleRuntime;
        Border = this.Visual?.GetGraphicalUiElementByName("Border") as global::Gum.GueDeriving.RoundedRectangleRuntime;
        RankText1 = this.Visual?.GetGraphicalUiElementByName("RankText1") as global::Gum.GueDeriving.TextRuntime;
        RankText2 = this.Visual?.GetGraphicalUiElementByName("RankText2") as global::Gum.GueDeriving.TextRuntime;
        SuitIcon = this.Visual?.GetGraphicalUiElementByName("SuitIcon") as global::Gum.GueDeriving.SpriteRuntime;
        Back = this.Visual?.GetGraphicalUiElementByName("Back") as global::Gum.GueDeriving.RoundedRectangleRuntime;
        BackOuterBorder = this.Visual?.GetGraphicalUiElementByName("BackOuterBorder") as global::Gum.GueDeriving.RoundedRectangleRuntime;
        BackInnerBorder = this.Visual?.GetGraphicalUiElementByName("BackInnerBorder") as global::Gum.GueDeriving.RoundedRectangleRuntime;
        CustomInitialize();
    }
    //Not assigning variables because Object Instantiation Type is set to By Name rather than Fully In Code
    partial void CustomInitialize();
}
