// A screen rectangle (ff33 named it for the chat panel first; the bars lay out around such rects).

namespace Xertrov.BossBars;

/// <summary>A screen rectangle in pixels (something the panel must stay clear of).</summary>
public readonly record struct ChatRect(float x0, float y0, float x1, float y1) {
    public bool overlaps_x(float a, float b) => x0 < b && a < x1;
}
