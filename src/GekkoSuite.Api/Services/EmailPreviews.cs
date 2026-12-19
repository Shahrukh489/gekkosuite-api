using System.Net;
using System.Text;

namespace GekkoSuite.Api.Services;

/// <summary>
/// Every email rendered with sample data, for the local preview page at /dev/emails (Development only; mapped in
/// Program.cs). Changing a template and refreshing the page shows the result, with no email sent.
/// </summary>
public static class EmailPreviews
{
    private const string SampleLink = "https://app.gekko-ai.com/set-password?token=EXAMPLE-ONE-TIME-TOKEN-1234567890";

    /// <summary>
    /// The emails, in the order the page lists them.
    /// </summary>
    /// <param name="logo">An organization logo to show in the header, or null for the name.</param>
    /// <returns>Key, list label and the rendered message.</returns>
    public static IReadOnlyList<(string Key, string Label, AccountEmails.Message Message)> All(EmailLayout.Logo? logo = null)
    {
        return
        [
            ("owner-welcome", "New organization welcome", AccountEmails.OrganizationWelcome("Ana", "Acme Supply Co.", SampleLink, 48)),
            ("staff-invite", "Staff invite", AccountEmails.StaffInvite("Ana", "Acme Supply Co.", SampleLink, 48, logo)),
            ("staff-reset", "Staff password reset", AccountEmails.StaffPasswordReset("Ana", "Acme Supply Co.", SampleLink, 1, logo)),
            ("dealer-invite", "Dealer portal invite", AccountEmails.DealerInvite("Priya Patel", "Acme Supply Co.", "Northwind Distributors", SampleLink.Replace("app.", "dealers."), 48, logo)),
            ("dealer-reset", "Dealer password reset", AccountEmails.DealerPasswordReset("Priya Patel", "Acme Supply Co.", "Northwind Distributors", SampleLink.Replace("app.", "dealers."), 1, logo)),
            ("dealer-invoice", "Dealer invoice", OrderEmails.DealerInvoice("Priya Patel", "Acme Supply Co.", "1061", "$53.04", "Net 30", logo)),
            ("dealer-declined", "Order declined", OrderEmails.DealerOrderDeclined("Priya Patel", "Acme Supply Co.", "1067", "This order would take the account over its $5,000 credit limit. Please pay invoice 1052 first.", logo)),
            ("dealer-shipped", "Order shipped", OrderEmails.DealerOrderShipped("Priya Patel", "Acme Supply Co.", "1061", "UPS", "1Z999AA10123456784", "https://www.ups.com/track?tracknum=1Z999AA10123456784", "Dec 16, 2026", "Box 1 of 2. The second box ships Friday.", "https://dealers.gekko-ai.com/orders/example", logo)),
            ("dealer-shipped-minimal", "Order shipped (no tracking)", OrderEmails.DealerOrderShipped("Priya Patel", "Acme Supply Co.", "1062", "Local delivery", null, null, "Dec 17, 2026", null, string.Empty, logo)),
        ];
    }

    /// <summary>
    /// The preview page: the list of emails on the left, the selected one on the right, at desktop or phone width.
    /// </summary>
    /// <returns>The page HTML.</returns>
    public static string IndexPage()
    {
        var items = new StringBuilder();
        foreach (var (key, label, message) in All())
        {
            items.Append($"""<a href="#" data-key="{key}" class="item"><b>{WebUtility.HtmlEncode(label)}</b><span>{WebUtility.HtmlEncode(message.Subject)}</span></a>""");
        }

        return $$"""
            <!DOCTYPE html>
            <html lang="en"><head><meta charset="utf-8"><title>Email previews · GekkoSuite</title>
            <style>
              body{margin:0;font:14px -apple-system,Segoe UI,Roboto,sans-serif;display:flex;height:100vh;background:#e4e4e7;color:#18181b}
              nav{width:300px;overflow:auto;background:#fff;border-right:1px solid #d4d4d8;padding:12px}
              h1{font-size:15px;margin:4px 8px 12px}
              .item{display:block;padding:10px;border-radius:8px;text-decoration:none;color:inherit;margin-bottom:2px}
              .item span{display:block;font-size:12px;color:#71717a;margin-top:2px}
              .item.on{background:#f0fdf4;outline:1px solid #86efac}
              main{flex:1;display:flex;flex-direction:column;align-items:center;overflow:auto;padding:16px}
              .bar{display:flex;gap:8px;margin-bottom:12px;align-items:center}
              .bar button{padding:6px 12px;border:1px solid #d4d4d8;background:#fff;border-radius:6px;cursor:pointer}
              .bar button.on{background:#18181b;color:#fff}
              #subject{font-weight:600;margin-right:12px}
              iframe{border:0;background:#fff;box-shadow:0 1px 4px rgba(0,0,0,.15);border-radius:8px;height:900px;width:100%;max-width:760px;transition:max-width .2s}
              iframe.phone{max-width:375px}
              pre{white-space:pre-wrap;background:#fff;padding:16px;border-radius:8px;max-width:640px;width:100%}
            </style></head>
            <body>
              <nav><h1>Email previews</h1>{{items}}<p style="font-size:12px;color:#71717a;margin:12px 8px">Sample data. Edit a template in Services/, rebuild, refresh.</p></nav>
              <main>
                <div class="bar"><span id="subject"></span>
                  <button id="desktop" class="on">Desktop</button><button id="phone">Phone</button><button id="text">Plain text</button><label style="margin-left:8px"><input type="checkbox" id="logo" checked> With logo</label></div>
                <iframe id="frame"></iframe><pre id="plain" hidden></pre>
              </main>
            <script>
              let key = null, mode = 'desktop';
              const frame = document.getElementById('frame'), plain = document.getElementById('plain');
              function show(k){ key = k;
                document.querySelectorAll('.item').forEach(a => a.classList.toggle('on', a.dataset.key === k));
                document.getElementById('subject').textContent = 'Subject: ' + document.querySelector('[data-key="'+k+'"] span').textContent;
                frame.src = '/dev/emails/' + k + (document.getElementById('logo').checked ? '?org=11111111-1111-1111-1111-111111111111' : '');
                fetch('/dev/emails/' + k + '/text').then(r => r.text()).then(t => plain.textContent = t); }
              function setMode(m){ mode = m; ['desktop','phone','text'].forEach(x => document.getElementById(x).classList.toggle('on', x === m));
                frame.hidden = m === 'text'; plain.hidden = m !== 'text'; frame.classList.toggle('phone', m === 'phone'); }
              document.querySelectorAll('.item').forEach(a => a.onclick = e => { e.preventDefault(); show(a.dataset.key); });
              ['desktop','phone','text'].forEach(x => document.getElementById(x).onclick = () => setMode(x));
              document.getElementById('logo').onchange = () => show(key);
              show(document.querySelector('.item').dataset.key);
            </script>
            </body></html>
            """;
    }
}
