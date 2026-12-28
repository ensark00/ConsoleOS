using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ConsoleOS.App.Services;
using ConsoleOS.Core.Models;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using RadioButton = System.Windows.Controls.RadioButton;

namespace ConsoleOS.App.Controls;

public partial class ProfileOverlayControl : System.Windows.Controls.UserControl
{
    public sealed class ProfileCardItem
    {
        public UserProfile Profile { get; init; } = null!;
        public string Username => Profile.Username;
        public string Initials => Profile.AvatarId switch
        {
            "nova" => "✦", "pulse" => "◆", "shield" => "◈", _ => string.IsNullOrWhiteSpace(Profile.Username)
            ? "P1"
            : new string(Profile.Username.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(p => char.ToUpperInvariant(p[0])).ToArray())
        };
        public string BadgeText => Profile.HasPin ? "PIN Protected" : "Local Profile";
        public Brush AvatarBrush
        {
            get
            {
                try
                {
                    if (ColorConverter.ConvertFromString(Profile.AccentColorHex) is Color c)
                        return new SolidColorBrush(c);
                }
                catch { }
                return new SolidColorBrush(Color.FromRgb(47, 128, 255));
            }
        }
    }

    private ConsoleRuntime? _runtime;
    private List<ProfileCardItem> _cards = new();
    private int _selectedIndex;
    private UserProfile? _pendingPinProfile;

    public event EventHandler<UserProfile>? ProfileSelected;
    public Action<string, bool, Action<string>>? OpenKeyboard { get; set; }

    public ProfileOverlayControl()
    {
        InitializeComponent();
    }

    public void Load(ConsoleRuntime runtime, bool forceCreate = false)
    {
        _runtime = runtime;
        TitleText.Text = runtime.L.T("Profile.SelectTitle");
        CreateTitleText.Text = runtime.L.T("Profile.CreateTitle");
        NewProfileBtn.Content = $"+ {runtime.L.T("Profile.CreateNew")}";
        UsernameLabel.Text = runtime.L.T("Profile.Username");
        AccentLabel.Text = runtime.L.T("Profile.Accent");
        PinCreateLabel.Text = runtime.L.T("Profile.PinOptional");
        CreatePinNoticeText.Text = runtime.L.T("Profile.PinNotice");
        PinNoticeLabel.Text = runtime.L.T("Profile.PinNotice");
        PinPromptTitle.Text = runtime.L.T("Profile.EnterPin");
        PinCancelBtn.Content = runtime.L.T("Common.Cancel");
        PinConfirmBtn.Content = runtime.L.T("Profile.Continue");
        CreateCancelBtn.Content = runtime.L.T("Common.Cancel");
        CreateSaveBtn.Content = runtime.L.T("Profile.Continue");

        RefreshCards();

        if (forceCreate || _cards.Count == 0)
            ShowCreateForm(allowCancel: _cards.Count > 0);
        else
            ShowSelectGrid();
    }

    public bool HandleControllerAction(ControllerAction action)
    {
        if (CreatePanel.Visibility == Visibility.Visible || PinPanel.Visibility == Visibility.Visible)
        {
            if (action == ControllerAction.Back)
            {
                if (PinPanel.Visibility == Visibility.Visible) OnPinCancel(this, new RoutedEventArgs());
                else if (CreateCancelBtn.Visibility == Visibility.Visible) ShowSelectGrid();
                return true;
            }
            if (OpenKeyboard is not null)
                return ControllerFocus.Handle(CreatePanel.Visibility == Visibility.Visible ? CreatePanel : PinPanel, action, OpenKeyboard);
            return true;
        }

        switch (action)
        {
            case ControllerAction.Left when _cards.Count > 0:
                _selectedIndex = Math.Max(0, _selectedIndex - 1);
                FocusSelectedCard();
                return true;
            case ControllerAction.Right when _cards.Count > 0:
                _selectedIndex = Math.Min(_cards.Count - 1, _selectedIndex + 1);
                FocusSelectedCard();
                return true;
            case ControllerAction.Confirm when _cards.Count > 0:
                ActivateCard(_cards[_selectedIndex].Profile);
                return true;
            case ControllerAction.Down:
            case ControllerAction.ContextMenu:
                ShowCreateForm(allowCancel: _cards.Count > 0);
                return true;
        }
        return false;
    }

    private void RefreshCards()
    {
        if (_runtime is null) return;
        _cards = _runtime.Profiles.Profiles.Select(p => new ProfileCardItem { Profile = p }).ToList();
        ProfilesList.ItemsSource = _cards;
        _selectedIndex = 0;
    }

    private void FocusSelectedCard()
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (ProfilesList.ItemContainerGenerator.ContainerFromIndex(_selectedIndex) is ContentPresenter cp)
            {
                if (VisualTreeHelper.GetChildrenCount(cp) > 0 && VisualTreeHelper.GetChild(cp, 0) is System.Windows.Controls.Button btn)
                    btn.Focus();
            }
        });
    }

    private void ShowSelectGrid()
    {
        SelectPanel.Visibility = Visibility.Visible;
        PinPanel.Visibility = Visibility.Collapsed;
        CreatePanel.Visibility = Visibility.Collapsed;
        FocusSelectedCard();
    }

    private void ShowCreateForm(bool allowCancel)
    {
        SelectPanel.Visibility = Visibility.Collapsed;
        PinPanel.Visibility = Visibility.Collapsed;
        CreatePanel.Visibility = Visibility.Visible;
        CreateCancelBtn.Visibility = allowCancel ? Visibility.Visible : Visibility.Collapsed;
        UsernameInput.Text = $"Player {(_runtime?.Profiles.Profiles.Count ?? 0) + 1}";
        PinCreateBox.Password = string.Empty;
        UsernameInput.Focus();
        UsernameInput.SelectAll();
    }

    private void ActivateCard(UserProfile profile)
    {
        if (_runtime is null) return;
        if (profile.HasPin)
        {
            _pendingPinProfile = profile;
            PinVerifyBox.Password = string.Empty;
            PinErrorText.Visibility = Visibility.Collapsed;
            SelectPanel.Visibility = Visibility.Collapsed;
            PinPanel.Visibility = Visibility.Visible;
            PinVerifyBox.Focus();
            return;
        }

        if (_runtime.Profiles.ActivateProfile(profile.Id))
            ProfileSelected?.Invoke(this, profile);
    }

    private void OnProfileCardClicked(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button { Tag: ProfileCardItem card })
            ActivateCard(card.Profile);
    }

    private void OnShowCreateClicked(object sender, RoutedEventArgs e)
        => ShowCreateForm(allowCancel: _cards.Count > 0);

    private void OnCreateCancel(object sender, RoutedEventArgs e) => ShowSelectGrid();

    private void OnCreateSave(object sender, RoutedEventArgs e)
    {
        if (_runtime is null) return;
        var accent = AccentPickerPanel.Children.OfType<RadioButton>()
            .FirstOrDefault(r => r.IsChecked == true)?.Tag as string ?? "#2F80FF";
        var pin = string.IsNullOrWhiteSpace(PinCreateBox.Password) ? null : PinCreateBox.Password.Trim();
        var avatar = (AvatarPicker.SelectedItem as ComboBoxItem)?.Tag as string ?? "orbit";
        var created = _runtime.Profiles.CreateProfile(UsernameInput.Text, avatar, accent, pin);
        _runtime.Profiles.ActivateProfile(created.Id, pin);
        ProfileSelected?.Invoke(this, created);
    }

    private void OnPinCancel(object sender, RoutedEventArgs e)
    {
        _pendingPinProfile = null;
        ShowSelectGrid();
    }

    private void OnPinConfirm(object sender, RoutedEventArgs e)
    {
        if (_runtime is null || _pendingPinProfile is null) return;
        if (_runtime.Profiles.ActivateProfile(_pendingPinProfile.Id, PinVerifyBox.Password))
        {
            var selected = _pendingPinProfile;
            _pendingPinProfile = null;
            ProfileSelected?.Invoke(this, selected);
        }
        else
        {
            PinErrorText.Text = _runtime.L.T("Profile.WrongPin");
            PinErrorText.Visibility = Visibility.Visible;
            PinVerifyBox.SelectAll();
        }
    }

    private void OnPinBoxKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
            OnPinConfirm(this, new RoutedEventArgs());
    }
}


