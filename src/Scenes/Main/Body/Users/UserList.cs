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

		if (!Visible) return;
		var focus = Main.Singleton.GetViewport().GuiGetFocusOwner();
		if (focus is not null || Main.Singleton.TopLayer.GetParent<Control>().Visible) return;
		Row.FocusTarget?.GrabFocus();
	}

	public Profile? FindProfile(string? id)
	{
		return id is null ? null : Row.RowItems.OfType<Profile>().FirstOrDefault(p => p.Id == id);
	}

	private async Task LoadUsers()
	{
		Main.Singleton.OptionsButton.Visible = false;
		Main.Singleton.ActiveProfile.Visible = false;
		Main.Singleton.HeaderLabel.Text = "";

		var profiles = await WolfApi.GetProfiles();

		Row.Clear();
		Sessions.SetProfileNames(profiles);
		AddProfiles(profiles);

		// Coming back from the app grid selects the profile that was open.
		var selected = profiles.Find(p => p.Id == WolfApi.ActiveProfile?.Id) ?? profiles.FirstOrDefault();
		selected?.CallDeferred(Control.MethodName.GrabFocus);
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
		var profile = Visible ? Row.FocusTarget : null;
		var session = Sessions.Visible ? Sessions.Row.FocusTarget : null;

		exit.FocusNeighborBottom = profile?.GetPath() ?? "";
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
