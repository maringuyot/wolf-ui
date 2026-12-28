using System.Linq;
using System.Threading.Tasks;
using Godot;
using Resources.WolfAPI;
using Skerga.GodotNodeUtilGenerator;
using WolfUI.Misc;

namespace WolfUI;

[Tool][SceneAutoConfigure]
public partial class Profile : Button, IRestorable<Profile>, IRowItem, IMenuOwner
{
    public const int LargeDiameter = 260;
    public const int SmallDiameter = 200;

    /// <param name="NameGap">Between the picture and the name.</param>
    /// <param name="NameSize">Font sizes.</param>
    /// <param name="ExtraWidth">How much wider than the picture the name can be.</param>
    private record Sizes(int Diameter, int Badge, int LockIcon, int NameGap,
        int NameSize, int SelectedNameSize, int ExtraWidth, int SelectedExtraWidth);

    private static readonly Sizes Large = new(LargeDiameter, 76, 36, LargeNameGap, 34, 40, 30, 60);
    private static readonly Sizes Small = new(SmallDiameter, 64, 30, 28, 32, 36, 30, 30);

    private const int LargeNameGap = 32;
    private const int NameLineHeight = 50;

    // Room for two lines, so that a long name isn't cut off when it is selected.
    public const int LargeHeight = LargeDiameter + LargeNameGap + 2 * NameLineHeight;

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

    private Sizes _sizes = Large;

    // The PIN panel is taller than the picture, so it starts higher.
    private const int MenuCenter = 294;

    private static ContextMenu Menu => Main.Singleton.Menu;

    public Control FocusTarget => this;

    public Rect2 MenuArea
    {
        get
        {
            var diameter = _sizes.Diameter;
            return new Rect2(GlobalPosition + new Vector2(0, diameter / 2f - MenuCenter), diameter, diameter);
        }
    }

    // The profile itself stays in its row, only what it shows is lifted.
    public void Lift()
    {
        Picture.Lift(GlobalPosition);
        NameLabel.Lift(GlobalPosition);
        UpdateName();
    }

    public void Lower()
    {
        Picture.Lower();
        NameLabel.Lower();
        Picture.Position = Vector2.Zero;
        UpdateName();
    }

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

        Pressed += OnPressed;
        AddChild(new ViewWatcher(Main.Singleton.Users, LoadPicture));
    }

    /// <summary>The apps that come with a profile are nodes too, and nothing else frees them.</summary>
    public void FreeApps()
    {
        Apps?.ForEach(a => a.Free());
        Apps = null;
    }

    private async void LoadPicture()
    {
        if (string.IsNullOrEmpty(IconPngPath)) return;
        if (await WolfApi.GetIcon(IconPngPath) is not { } picture || !IsInstanceValid(this)) return;
        ProfileIcon.Texture = picture;
        ProfileIcon.SelfModulate = Colors.White;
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
        _sizes = small ? Small : Large;

        CustomMinimumSize = new Vector2(_sizes.Diameter, NameTop + 2 * NameLineHeight);
        Picture.CustomMinimumSize = new Vector2(_sizes.Diameter, _sizes.Diameter);
        Picture.Size = Picture.CustomMinimumSize; // Second, because it can't be smaller than the minimum.
        LockBadge.CustomMinimumSize = new Vector2(_sizes.Badge, _sizes.Badge);
        LockBadge.OffsetLeft = LockBadge.OffsetTop = -_sizes.Badge;
        LockIcon.Size = new Vector2(_sizes.LockIcon, _sizes.LockIcon);
        LockIcon.Position = (LockBadge.CustomMinimumSize - LockIcon.Size) / 2;
        UpdateName();
    }

    private int NameTop => _sizes.Diameter + _sizes.NameGap;

    // The selected name is larger and may use a second line, the others are cut off.
    private void UpdateName()
    {
        var selected = HasFocus() || (!Engine.IsEditorHint() && Menu.IsOpenFor(this));
        FocusRing.Visible = selected;

        NameLabel.ThemeTypeVariation = selected ? "ProfileNameSelected" : "ProfileName";
        NameLabel.AddThemeFontSizeOverride("font_size", selected ? _sizes.SelectedNameSize : _sizes.NameSize);
        NameLabel.AutowrapMode = selected ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off;
        NameLabel.MaxLinesVisible = selected ? 2 : 1;

        var extraWidth = selected ? _sizes.SelectedExtraWidth : _sizes.ExtraWidth;
        NameLabel.Size = new Vector2(_sizes.Diameter + extraWidth, selected ? 2 * NameLineHeight : NameLineHeight);
        var origin = NameLabel.TopLevel ? GlobalPosition : Vector2.Zero;
        NameLabel.Position = origin + new Vector2(-extraWidth / 2f, NameTop);
    }

    private void OnPressed()
    {
        if (Pin is null)
        {
            ShowApps();
            return;
        }

        Menu.OpenForm(this, $"{ProfileName}’s PIN", new MenuForm.Options("Continue", pin =>
        {
            if (!pin!.SequenceEqual(Pin)) return Task.FromResult<string?>(MenuForm.IncorrectPin);
            Menu.Close();
            ShowApps();
            return Task.FromResult<string?>(null);
        })
        {
            PinLabel = "PIN"
        });
    }

    private void ShowApps()
    {
        WolfApi.ActiveProfile = this;
        Main.Singleton.Apps.Show();
    }
}
