namespace SnipTex.Services;

public interface IUserNotifier
{
    void ShowInfo(string title, string message, Action? onClick = null);
    void ShowError(string title, string message, Action? onClick = null);
}
