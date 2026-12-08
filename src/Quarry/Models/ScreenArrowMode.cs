namespace Quarry.Models
{
    public enum ScreenArrowMode
    {
        Off,
        // Only after you pick a target (Guide me, a row's arrow, or the Guide next keybind).
        WhenGuiding,
        // Also for the nearest Target List objective when nothing is picked.
        Always,
    }
}
