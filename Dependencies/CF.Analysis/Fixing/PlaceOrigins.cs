using System;
using System.Collections.Generic;
using System.Globalization;

namespace CF.Analysis.Fixing;

/// <summary>
/// Tells where a place of the text now started in the original text. Where an edit takes out the start of a construct, a place
/// that starts at the position it moved to may have been there before or come from the text that followed, and the position
/// alone cannot say: the places the original had are moved forward, and a place now is the one of its own kind that moved to
/// where it starts. A place no original place moved to is taken back through the trail.
/// </summary>
internal sealed class PlaceOrigins
{
    private readonly IReadOnlyList<PlaceKey> _originals;
    private readonly PositionTrail _trail;
    private readonly Dictionary<string, int> _images = new Dictionary<string, int>(StringComparer.Ordinal);

    public PlaceOrigins(IReadOnlyList<PlaceKey> originals, PositionTrail trail)
    {
        _originals = originals;
        _trail = trail;

        Refresh();
    }

    /// <summary>Moves the places of the original text forward again, after the trail has grown.</summary>
    public void Refresh()
    {
        _images.Clear();

        foreach(var original in _originals)
        {
            var image = ImageId(original.Kind, _trail.ToNow(original.Start));

            if(!_images.ContainsKey(image))
                _images.Add(image, original.Start);
        }
    }

    /// <summary>The position in the original text where a place of the text now started.</summary>
    /// <param name="kind">The kind of the place, as <see cref="PlaceKey.KindOf" /> says.</param>
    /// <param name="now">Where it starts in the text now.</param>
    public int OriginOf(string kind, int now)
    {
        if(_images.TryGetValue(ImageId(kind, now), out var origin))
            return origin;

        return _trail.ToOriginal(now);
    }

    private static string ImageId(string kind, int now)
    {
        return kind + "@" + now.ToString(CultureInfo.InvariantCulture);
    }
}