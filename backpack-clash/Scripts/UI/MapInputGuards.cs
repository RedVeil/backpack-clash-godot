using Godot;

namespace BackpackClash.UI;

public static class MapInputGuards
{
    public static bool IsMapUiTextInputFocused(Viewport viewport)
    {
        var focus = viewport.GuiGetFocusOwner();
        if (focus is not LineEdit and not TextEdit) return false;
        var control = focus as Control;
        while (control is not null)
        {
            if (control.IsInGroup("map_ui")) return true;
            control = control.GetParent() as Control;
        }

        return false;
    }

    public static bool IsPointerOverMapUi(Viewport viewport)
    {
        var control = viewport.GuiGetHoveredControl();
        while (control is not null)
        {
            if (control.IsInGroup("map_ui")) return true;
            control = control.GetParent() as Control;
        }

        return false;
    }
}