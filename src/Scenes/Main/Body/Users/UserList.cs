using Godot;
using Resources.WolfAPI;
using Skerga.GodotNodeUtilGenerator;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace WolfUI;

[Tool][SceneAutoConfigure]
public partial class UserList : Control
{
	private const int LargeSeparation = 96;
	private const int SmallSeparation = 46;

	private ScrollRow Row => (ScrollRow)ProfilesRow;
	private LobbiesContainer Sessions => (LobbiesContainer)LobbiesContainer;
	private MessageScreen EmptyMessage => (MessageScreen)Message;

	/// <summary>True once the profiles, or the message that there are none, can be shown.</summary>
	public bool IsLoaded { get; private set; }

	private int _loadCount;

	// Called when the node enters the scene tree for the first time.
	public override async void _Ready()
	{
		if (Engine.IsEditorHint())
		{
			EditorMockupReady();
			return;
		}

		Row.Changed += UpdateNeighbors;
		Row.Resized += UpdateLayout;
		Sessions.Row.Changed += UpdateNeighbors;
		Sessions.VisibilityChanged += UpdateNeighbors;

		await LoadUsers();

		Visible = true;

		VisibilityChanged += async () =>
		{
			UpdateNeighbors();
			if (Visible)
			{
				await LoadUsers();
			}
		};
	}

	public override void _Process(double delta)
	{
		if (Engine.IsEditorHint())
		{
			return;
		}

		if (!Visible || Main.Singleton.IsConnectionLost || ((AppMenu)Main.Singleton.AppMenu).Visible) return;
		var focus = Main.Singleton.GetViewport().GuiGetFocusOwner();
		if (focus is not null || Main.Singleton.TopLayer.GetParent<Control>().Visible) return;
		(EmptyMessage.Visible ? EmptyMessage.Button : Row.FocusTarget)?.GrabFocus();
	}

	public void Reload() => _ = LoadUsers();

	public void ReloadSessions() => _ = Sessions.Reload();

	public Profile? FindProfile(string? id)
	{
		return id is null ? null : Row.RowItems.OfType<Profile>().FirstOrDefault(p => p.Id == id);
	}

	private async Task LoadUsers()
	{
		Main.Singleton.OptionsButton.Visible = false;
		Main.Singleton.ActiveProfile.Visible = false;
		Main.Singleton.HeaderLabel.Text = "Wolf";
		Main.Singleton.HeaderLogo.Show();

		var load = ++_loadCount;
		ShowPlaceholdersLater(load);
		var profiles = await WolfApi.GetProfiles();
		profiles?.ForEach(p => p.FreeApps());
		if (load != _loadCount)
		{
			profiles?.ForEach(p => p.Free());
			return;
		}

		_loadCount++; // Too late for placeholders.
		IsLoaded = true;
		Row.Clear();
		// Loads again once Wolf can be reached.
		if (profiles is null && !WolfApi.IsReachable) return;
		if (profiles is not { Count: > 0 })
		{
			ShowMessage(profiles is null);
			return;
		}

		EmptyMessage.Hide();
		Sections.Show();
		Sessions.SetProfileNames(profiles);
		AddProfiles(profiles);

		// Coming back from the app grid selects the profile that was open.
		var selected = profiles.Find(p => p.Id == WolfApi.ActiveProfile?.Id) ?? profiles.FirstOrDefault();
		selected?.CallDeferred(Control.MethodName.GrabFocus);
	}

	private async void ShowPlaceholdersLater(int load)
	{
		await ToSignal(GetTree().CreateTimer(Placeholder.Delay), SceneTreeTimer.SignalName.Timeout);
		if (load != _loadCount || Row.RowItems.Any()) return;

		EmptyMessage.Hide();
		Sections.Show();
		for (var i = 0; i < 3; i++)
			Row.Items.AddChild(Placeholder.ForProfile(i));
		Row.SetSeparation(LargeSeparation);
	}

	private void ShowMessage(bool hasFailed)
	{
		Sections.Hide();
		var exit = Main.Singleton.ExitButton;
		EmptyMessage.Open(new MessageScreen.Content(
			GD.Load<Texture2D>("res://Icons/Wolf-UI/no-profiles.svg"),
			hasFailed ? "Couldn’t load the profiles" : "No profiles yet",
			hasFailed ? "Wolf is connected, but it didn’t send its profiles." : "Wolf is connected, but it has no profiles to show.",
			"Try again",
			Reload,
			hasFailed ? "Wolf’s log may tell what went wrong." : $"Add a profile to Wolf’s {Main.Bold("config.toml")}, then try again."), exit);
		exit.FocusNeighborBottom = EmptyMessage.Button.GetPath();
	}

	private void AddProfiles(List<Profile> profiles)
	{
		for (var i = 0; i < profiles.Count; i++)
		{
			profiles[i].SetAvatarColor(i);
			Row.Items.AddChild(profiles[i]);
		}
		UpdateLayout();
	}

	// Pictures get smaller when they don't all fit. When that isn't enough, the row scrolls.
	private void UpdateLayout()
	{
		var profiles = Row.RowItems.OfType<Profile>().ToList();
		var largeWidth = profiles.Count * (Profile.LargeDiameter + LargeSeparation) - LargeSeparation;
		var small = largeWidth > Row.AvailableWidth;

		Row.SetSeparation(small ? SmallSeparation : LargeSeparation);
		Row.SetArrowCenter(ScrollRow.VerticalPadding + (small ? Profile.SmallDiameter : Profile.LargeDiameter) / 2f);
		foreach (var profile in profiles)
			profile.SetSmall(small);
	}

	// Up and down move between the exit button, the profiles and the sessions.
	private void UpdateNeighbors()
	{
		var exit = Main.Singleton.ExitButton;
		var profile = Row.FocusTarget;
		var session = Sessions.Visible ? Sessions.Row.FocusTarget : null;

		if (!Visible || EmptyMessage.Visible || Main.Singleton.IsConnectionLost) return;

		var update = Main.Singleton.UpdateButton;
		exit.FocusNeighborBottom = update.FocusNeighborBottom = profile?.GetPath() ?? "";
		foreach (var item in Row.RowItems.OfType<IRowItem>())
		{
			item.FocusTarget.FocusNeighborTop = exit.GetPath();
			item.FocusTarget.FocusNeighborBottom = (session ?? item.FocusTarget).GetPath();
		}
		foreach (var item in Sessions.Row.RowItems.OfType<IRowItem>())
		{
			item.FocusTarget.FocusNeighborTop = (profile ?? exit).GetPath();
			item.FocusTarget.FocusNeighborBottom = item.FocusTarget.GetPath();
		}
	}

	private void EditorMockupReady()
	{
		string[] names = ["One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine"];
		AddProfiles(names.Select(Profile.Create).ToList());
	}
}
