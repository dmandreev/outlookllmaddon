using System;
using Microsoft.Office.Interop.Outlook;

namespace AdvDec.MailSage.Services;

public static class ReplyComposerService
{
    public static MailItem CreateReply(MailItem original)
    {
        if (original == null)
            throw new ArgumentNullException(nameof(original));

        var reply = original.Reply();
        reply.Display();
        return reply;
    }
}
