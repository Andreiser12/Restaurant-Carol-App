using MudBlazor;

namespace RestaurantCarol.Client.Components;

/// <summary>Confirmation dialogs (MudBlazor message box) used instead of the browser's confirm().</summary>
public static class DialogExtensions
{
    public static async Task<bool> ConfirmAsync(this IDialogService dialogs, string title, string message, string yesText)
    {
        var answer = await dialogs.ShowMessageBoxAsync(title, message, yesText: yesText, cancelText: "Back");
        return answer == true;
    }
}
