namespace AdvDec.MailSage.Services;

internal static class ReplyTyperFactory
{
    public static IReplyTyper Create()
    {
        if (RegistryService.GetUseKeyboardTyper())
        {
            AddInLogger.Info("ReplyTyperFactory: using KeyboardReplyTyper (registry flag enabled).");
            return new KeyboardReplyTyper();
        }

        AddInLogger.Info("ReplyTyperFactory: using WordEditorReplyTyper.");
        return new WordEditorReplyTyper();
    }
}
