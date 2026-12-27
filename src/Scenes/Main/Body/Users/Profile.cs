using System.Collections.Generic;
using System.Linq;
using Godot;
using Resources.WolfAPI;
using Skerga.GodotNodeUtilGenerator;
using WolfUI.Misc;

namespace WolfUI;

[Tool][SceneAutoConfigure]
public partial class Profile : Button, IRestorable<Profile>, IRowItem
{
    public const int LargeDiameter = 260;
    public const int SmallDiameter = 200;

    // Background and figure of the default picture.
    private static readonly (Color Back, Color Front)[] AvatarColors =
    [
        (new Color("1d3a52"), new Color("7fb2d0")),
        (new Color("5a2338"), new Color("e2647a")),
        (new Color("23443a"), new Color("6fbf95")),
        (new Color("33305e"), new Color("928be0")),
        (new Color("7a3417"), new Color("f29a4a")),
        (new Color("174a57"), new Color("4fc0c4")),
        (new Color("4d2a5c"), new Color("c084d4")),
        (new Color("5c3a1e"), new Color("d9a25a"))
    ];

    private bool _small;

    public Control FocusTarget => this;

    [Signal]
    private delegate void EnteredViewEventHandler();
    private bool _wasInView = false;
    //public Profile profile;
    
    public static Profile Restore()
    {
        return Create();
    }

    public static Profile Create(string name)
    {
        var obj = Create();
        obj.Name = name;
        return obj;
    }
#nullable disable
    private Profile() { }
#nullable enable

    public override void _Ready()
    {
        NameLabel.Text = ProfileName ?? Name;
        LockBadge.Visible = Pin is not null;
        FocusEntered += UpdateName;
        FocusExited += UpdateName;
        UpdateName();

        if (Engine.IsEditorHint())
        {
            return;
        }

        //Profile profileNode = Profile.New(profile);
        Pressed += OnPressed;
        EnteredView += OnEnteredView;
    }

    private async void OnEnteredView()
    {
        if (IconPngPath is not null && IconPngPath != "")
        {
            if (await WolfApi.GetIcon(IconPngPath) is { } picture)
            {
                ProfileIcon.Texture = picture;
                ProfileIcon.SelfModulate = Colors.White;
            }
        }
    }

    /// <summary>Picks the colors of the default picture, so that neighbors look different.</summary>
    public void SetAvatarColor(int index)
    {
        var (back, front) = AvatarColors[index % AvatarColors.Length];
        Art.SelfModulate = back;
        ProfileIcon.SelfModulate = front;
    }

    public void SetSmall(bool small)
    {
        _small = small;
        var diameter = small ? SmallDiameter : LargeDiameter;
        var badge = small ? 64 : 76;

        // Room for two lines, so that a long name isn't cut off when it is selected.
        CustomMinimumSize = new Vector2(diameter, NameTop + 2 * NameLineHeight);
        Picture.CustomMinimumSize = Picture.Size = new Vector2(diameter, diameter);
        LockBadge.CustomMinimumSize = new Vector2(badge, badge);
        LockBadge.OffsetLeft = LockBadge.OffsetTop = -badge;
        LockIcon.Size = small ? new Vector2(30, 30) : new Vector2(36, 36);
        LockIcon.Position = (LockBadge.CustomMinimumSize - LockIcon.Size) / 2;
        UpdateName();
    }

    private const int NameLineHeight = 50;
    private int NameTop => _small ? SmallDiameter + 28 : LargeDiameter + 32;

    // The selected name is larger and may use a second line, the others are cut off.
    private void UpdateName()
    {
        var selected = HasFocus();
        FocusRing.Visible = selected;

        NameLabel.ThemeTypeVariation = selected ? "ProfileNameSelected" : "ProfileName";
        NameLabel.AddThemeFontSizeOverride("font_size", (selected, _small) switch
        {
            (true, false) => 40,
            (true, true) => 36,
            (false, false) => 34,
            (false, true) => 32
        });
        NameLabel.AutowrapMode = selected ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off;
        NameLabel.MaxLinesVisible = selected ? 2 : 1;

        var diameter = _small ? SmallDiameter : LargeDiameter;
        var width = diameter + (selected && !_small ? 60 : 30);
        NameLabel.Size = new Vector2(width, selected ? 2 * NameLineHeight : NameLineHeight);
        NameLabel.Position = new Vector2((diameter - width) / 2f, NameTop);
    }
    
    private async void OnPressed()
    {
        if (Pin is not null)
        {
            var focus = GetViewport().GuiGetFocusOwner();
            var pin = await PinInput.RequestPin();
            if (!pin.SequenceEqual(Pin))
            {
                await QuestionDialogue.OpenDialogue<bool>(
                    "Incorrect Pin",
                    "The entered Pin is incorrect",
                    new Dictionary<string, bool>
                    {
                        {"OK", false}
                    });
                focus.GrabFocus();
                return;
            }
        }

        WolfApi.ActiveProfile = this;

        if(Main.Singleton.AppList is AppList appMenu)
            appMenu.Visible = true;
    }
    
    public override void _Process(double delta)
    {
        if (Engine.IsEditorHint())
		{
			return;
		}


        if (_wasInView || !GetGlobalRect().
                Intersection(Main.Singleton.GetNode<Control>("%UserList").GetGlobalRect())
                .HasArea()) return;
        
        EmitSignalEnteredView();
        _wasInView = true;
    }


}
