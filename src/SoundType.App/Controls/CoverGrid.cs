using System.Windows.Controls.Primitives;
using Size = System.Windows.Size;

namespace SoundType.App.Controls;

/// <summary>Fit whole columns of artwork and keep the last, incomplete row left-aligned.</summary>
public sealed class CoverGrid : UniformGrid
{
    protected override Size MeasureOverride(Size constraint)
    {
        int count = double.IsFinite(constraint.Width) ? Math.Max(1, (int)(constraint.Width / 174)) : 3;
        if (Columns != count) Columns = count;
        return base.MeasureOverride(constraint);
    }
}
