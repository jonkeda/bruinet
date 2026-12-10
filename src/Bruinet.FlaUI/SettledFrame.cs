namespace Bruinet.FlaUI;

// Takes captures until two in a row are the same picture, so a still is not a frame of an animation (AD-068); when
// the bound comes first, the latest picture.
internal static class SettledFrame
{
    internal static byte[] Take(Func<byte[]> capture, Action pause, Func<bool> pastBound)
    {
        var previous = capture();
        while (!pastBound())
        {
            pause();
            var current = capture();
            if (current.AsSpan().SequenceEqual(previous))
            {
                return current;
            }

            previous = current;
        }

        return previous;
    }
}
