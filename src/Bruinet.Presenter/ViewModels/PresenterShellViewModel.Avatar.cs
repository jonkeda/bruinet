using Bruinet.Narrator;

namespace Bruinet.Presenter.ViewModels;

// The avatar, next to the voice: chosen from the avatars the suite can name, and written to the suite's
// video.settings.md, where a recording by anyone reads it. Unlike the voice it is the suite's setting, not this
// machine's: a video with another presenter is another video.
public sealed partial class PresenterShellViewModel
{
    private const string NoAvatarChoice = "No avatar";

    private string _avatarStatus = string.Empty;

    /// <summary>The avatars the suite can name, those that go with the chosen voice first; before them, none.</summary>
    public IReadOnlyList<string> AvatarChoices
    {
        get
        {
            if (AvatarSuite() is not { } suite)
            {
                return [NoAvatarChoice];
            }

            var avatars = BddAvatars.All(Path.Combine(suite, "x" + BddVideoScript.Extension));
            return [NoAvatarChoice, .. avatars.OrderBy(avatar => avatar.GoesWith(_voice) ? 0 : 1).Select(avatar => avatar.Name)];
        }
    }

    /// <summary>The avatar the suite's settings name, by its name on the Settings page; setting it writes the suite's <c>video.settings.md</c>.</summary>
    public string AvatarChoice
    {
        get
        {
            var said = AvatarSettingsFile() is { } file && File.Exists(file)
                ? BddVideoSettings.Read(File.ReadAllText(file), file).LastOrDefault(setting => setting.Language is null && setting.Field.Equals("Avatar", StringComparison.OrdinalIgnoreCase))?.Value
                : null;
            return said is null || said.Equals("off", StringComparison.OrdinalIgnoreCase)
                ? NoAvatarChoice
                : AvatarChoices.FirstOrDefault(choice => choice.Equals(said.Equals("on", StringComparison.OrdinalIgnoreCase) ? BddAvatar.BuiltIn : said, StringComparison.OrdinalIgnoreCase)) ?? NoAvatarChoice;
        }

        set
        {
            if (value is null || AvatarSettingsFile() is not { } file || string.Equals(value, AvatarChoice, StringComparison.Ordinal))
            {
                return;
            }

            var text = File.Exists(file) ? File.ReadAllText(file) : string.Empty;
            File.WriteAllText(file, BddVideoSettings.With(text, "Avatar", value == NoAvatarChoice ? "off" : value));
            AvatarStatus = $"Written to {file}.";
            OnPropertyChanged();
            OnPropertyChanged(nameof(AvatarNote));
        }
    }

    /// <summary>What choosing an avatar did: the file it was written to.</summary>
    public string AvatarStatus
    {
        get => _avatarStatus;
        private set => SetProperty(ref _avatarStatus, value);
    }

    /// <summary>Where the avatar is kept, and whether the chosen one goes with the chosen voice.</summary>
    public string AvatarNote
    {
        get
        {
            if (AvatarSuite() is not { } suite)
            {
                return "Open a suite to choose its avatar.";
            }

            var chosen = AvatarChoice;
            var info = chosen == NoAvatarChoice ? null : BddAvatars.Find(chosen, Path.Combine(suite, "x" + BddVideoScript.Extension));
            return info is not null && !info.GoesWith(_voice)
                ? $"{info.Name} goes with {string.Join(", ", info.Voices)}: not with the voice above."
                : $"The suite's setting, in {BddVideoSettings.FileName}: every recording of the suite uses it, unless a script names its own.";
        }
    }

    // The avatar's list follows the voice: the avatars that go with it come first.
    private void VoiceChangedForAvatar()
    {
        OnPropertyChanged(nameof(AvatarChoices));
        OnPropertyChanged(nameof(AvatarChoice));
        OnPropertyChanged(nameof(AvatarNote));
    }

    private string? AvatarSuite() => Narrator.ConfigDirectory ?? WorkspacePath;

    private string? AvatarSettingsFile() => AvatarSuite() is { } suite ? Path.Combine(suite, BddVideoSettings.FileName) : null;
}
