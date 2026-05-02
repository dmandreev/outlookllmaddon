using System.Threading;
using System.Threading.Tasks;
using Microsoft.Office.Interop.Outlook;

namespace AdvDec.MailSage.Services;

public interface IReplyTyper
{
    Task TypeReplyAsync(MailItem replyItem, string markdownText, CancellationToken cancellationToken);
}
