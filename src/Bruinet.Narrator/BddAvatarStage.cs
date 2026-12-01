using Bruinet.Core.Recording;

namespace Bruinet.Narrator;

/// <summary>Where the avatar stands during one scene of a video.</summary>
/// <param name="Scene">The scene's number in the script, from 1.</param>
/// <param name="Start">When the scene starts in the video, in seconds.</param>
/// <param name="End">When it ends.</param>
/// <param name="Box">Where the avatar stands, in the video's pixels; null when the scene has none.</param>
public sealed record BddAvatarSpot(int Scene, double Start, double End, BddBox? Box)
{
    /// <summary>Why the scene has no avatar when the script did not ask for that; null otherwise.</summary>
    public string? Why { get; init; }
}

/// <summary>
/// Places the avatar scene by scene: in the video's corner, in the corner a scene or slide names, large
/// beside a slide, not at all, or (<c>AvatarPlace | auto</c>) in the corner furthest from what the scene
/// acts on. It never moves within a scene.
/// </summary>
public static class BddAvatarStage
{
    private static readonly BddAvatarPlace[] Corners = [BddAvatarPlace.BottomRight, BddAvatarPlace.BottomLeft, BddAvatarPlace.TopRight, BddAvatarPlace.TopLeft];

    /// <summary>A square in a corner of the video.</summary>
    /// <param name="place">The corner; bottom-right for <see cref="BddAvatarPlace.Auto"/>.</param>
    /// <param name="size">Its height as a percentage of the video's.</param>
    /// <param name="width">The video's width.</param>
    /// <param name="height">The video's height.</param>
    public static BddBox Corner(BddAvatarPlace place, int size, int width, int height)
    {
        var side = Math.Max(2, (int)Math.Round(height * size / 100d) / 2 * 2);
        var margin = (int)Math.Round(height * 0.025);
        var left = place is BddAvatarPlace.BottomLeft or BddAvatarPlace.TopLeft;
        var top = place is BddAvatarPlace.TopLeft or BddAvatarPlace.TopRight;
        return new BddBox(left ? margin : width - side - margin, top ? margin : height - side - margin, side, side);
    }

    /// <summary>The square of an avatar beside a slide: large, at the right, half way up.</summary>
    /// <param name="width">The video's width.</param>
    /// <param name="height">The video's height.</param>
    public static BddBox Beside(int width, int height)
    {
        var side = Math.Max(2, (int)Math.Round(height * BddAvatar.BesideSize / 100d) / 2 * 2);
        return new BddBox(width - side - (int)Math.Round(width * 0.05), (height - side) / 2 / 2 * 2, side, side);
    }

    /// <summary>Where the avatar stands in each scene.</summary>
    /// <param name="avatar">The avatar, with what its scenes and slides say.</param>
    /// <param name="scenes">The video's scenes, in order.</param>
    /// <param name="width">The video's width.</param>
    /// <param name="height">The video's height.</param>
    public static IReadOnlyList<BddAvatarSpot> Spots(BddAvatar avatar, IReadOnlyList<BddSceneTimeline> scenes, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(avatar);
        ArgumentNullException.ThrowIfNull(scenes);
        var spots = new List<BddAvatarSpot>();
        var start = 0d;
        foreach (var scene in scenes)
        {
            var end = start + scene.Duration;
            var said = avatar.Scenes.LastOrDefault(own => own.Number == scene.Number);
            string? why = null;
            var box = said?.Stand switch
            {
                BddAvatarStand.Off => null,
                BddAvatarStand.Beside => Beside(width, height),
                BddAvatarStand.Corner => Corner(said.Place ?? avatar.Place, avatar.Size, width, height),
                _ when avatar.Place == BddAvatarPlace.Auto => Free(avatar, scene, width, height, out why),
                _ => Corner(avatar.Place, avatar.Size, width, height),
            };
            spots.Add(new BddAvatarSpot(scene.Number, start, end, box) { Why = why });
            start = end;
        }

        return spots;
    }

    /// <summary>The side of the pictures the avatar is drawn at: its largest spot's, so a smaller one is scaled down, never up.</summary>
    /// <param name="spots">Where it stands.</param>
    public static int FrameSide(IReadOnlyList<BddAvatarSpot> spots)
    {
        ArgumentNullException.ThrowIfNull(spots);
        return spots.Where(spot => spot.Box is not null).Select(spot => spot.Box!.Width).DefaultIfEmpty(2).Max();
    }

    /// <summary>Where an action's control is in the video's picture: through the area the scene's video shows.</summary>
    /// <param name="scene">The scene.</param>
    /// <param name="bounds">The control's bounds as the interaction log has them.</param>
    internal static (double X, double Y, double Width, double Height) InPicture(BddSceneTimeline scene, BddBox bounds)
    {
        var source = scene.Source ?? new BddBox(0, 0, scene.Width, scene.Height);
        var (scaleX, scaleY) = (scene.Width / (double)Math.Max(1, source.Width), scene.Height / (double)Math.Max(1, source.Height));
        return ((bounds.X - source.X) * scaleX, (bounds.Y - source.Y) * scaleY, bounds.Width * scaleX, bounds.Height * scaleY);
    }

    // The corner no action of the scene touches, the furthest from them all; none when every corner is acted in.
    private static BddBox? Free(BddAvatar avatar, BddSceneTimeline scene, int width, int height, out string? why)
    {
        why = null;
        var acted = (scene.Interactions ?? [])
            .Where(interaction => interaction.Kind != InteractionKind.Key && !interaction.Bounds.IsEmpty && scene.Width > 0)
            .Select(interaction => InPicture(scene, interaction.Bounds))
            .ToList();
        if (acted.Count == 0)
        {
            return Corner(BddAvatarPlace.BottomRight, avatar.Size, width, height);
        }

        BddBox? best = null;
        var furthest = -1d;
        foreach (var corner in Corners)
        {
            var box = Corner(corner, avatar.Size, width, height);

            // A little room round the avatar: an action right beside it is still under its nose.
            var room = box.Width * 0.1;
            if (acted.Any(control => control.X < box.X + box.Width + room && control.X + control.Width > box.X - room && control.Y < box.Y + box.Height + room && control.Y + control.Height > box.Y - room))
            {
                continue;
            }

            var (centreX, centreY) = (box.X + (box.Width / 2d), box.Y + (box.Height / 2d));
            var nearest = acted.Min(control => Math.Sqrt(Math.Pow(control.X + (control.Width / 2) - centreX, 2) + Math.Pow(control.Y + (control.Height / 2) - centreY, 2)));
            if (nearest > furthest)
            {
                (best, furthest) = (box, nearest);
            }
        }

        if (best is null)
        {
            why = $"Scene {scene.Number} ({scene.Name}) acts in all four corners, so it has no avatar (AvatarPlace | auto).";
        }

        return best;
    }
}
