using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace Backend.Services;

/// <summary>Une ligne de l'aperçu d'emploi du temps affiché dans l'email.</summary>
public sealed record EdtMailItem(
    string Jour, string Debut, string Fin, string Matiere, string? Salle, string? Enseignant);

public class EmailService(IConfiguration config, ILogger<EmailService> logger)
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };

    // Couleurs de la charte (identiques à l'application)
    private const string Brand = "#2f5597";
    private const string BrandSoft = "#e8eefb";
    private const string Ink = "#1d2433";
    private const string Muted = "#6b7280";
    private const string Line = "#e3e8f0";
    private const string Page = "#f1f4f9";
    private const string Font = "'Segoe UI',Roboto,Helvetica,Arial,sans-serif";

    private static readonly string[] OrdreJours =
        ["Lundi", "Mardi", "Mercredi", "Jeudi", "Vendredi", "Samedi", "Dimanche"];

    private const int MaxLignesEmail = 40;

    private string AppName => config["App:Name"] ?? "E-Campus";
    private string LoginUrl => config["App:LoginUrl"] ?? "";

    /// <summary>
    /// URL racine de l'application. Utilise App:BaseUrl si présent,
    /// sinon l'origine (schéma + hôte) de App:LoginUrl.
    /// </summary>
    private string BaseUrl
    {
        get
        {
            var explicitUrl = config["App:BaseUrl"];
            if (!string.IsNullOrWhiteSpace(explicitUrl)) return explicitUrl.TrimEnd('/');
            return Uri.TryCreate(LoginUrl, UriKind.Absolute, out var u)
                ? u.GetLeftPart(UriPartial.Authority)
                : LoginUrl.TrimEnd('/');
        }
    }

    /// Envoie un email via Brevo (API) ou SMTP. Renvoie false en cas d'échec.
    public async Task<bool> SendAsync(string toEmail, string toName, string subject, string htmlBody)
    {
        try
        {
            var s = config.GetSection("Email");

            var host = s["Host"];
            var username = s["Username"];
            var password = s["Password"];
            var fromAddress = s["FromAddress"];
            var fromName = s["FromName"] ?? AppName;
            var brevoApiKey = s["BrevoApiKey"];

            // ----- Mode API Brevo -----
            if (!string.IsNullOrWhiteSpace(brevoApiKey))
            {
                if (string.IsNullOrWhiteSpace(fromAddress))
                {
                    logger.LogError("Email:FromAddress est obligatoire (expéditeur vérifié dans Brevo).");
                    return false;
                }

                var sent = await SendViaBrevoApiAsync(brevoApiKey, fromAddress, fromName, toEmail, toName, subject, htmlBody);
                if (sent) logger.LogInformation("Email « {Subject} » envoyé à {Email} (API Brevo)", subject, toEmail);
                return sent;
            }

            // ----- Mode SMTP -----
            if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(fromAddress) ||
                !int.TryParse(s["Port"], out var port))
            {
                logger.LogWarning("Configuration Email incomplète (Host, Port, FromAddress). Email ignoré pour {Email}.", toEmail);
                return false;
            }

            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(fromName, fromAddress));
            message.To.Add(new MailboxAddress(toName, toEmail));
            message.Subject = subject;
            message.Body = new BodyBuilder { HtmlBody = htmlBody }.ToMessageBody();

            using var client = new SmtpClient { Timeout = 15000 };

            // Contourne le bug Windows/MailKit : erreur de révocation de certificat
            client.ServerCertificateValidationCallback = (sender, certificate, chain, sslPolicyErrors) =>
            {
                if (sslPolicyErrors == System.Net.Security.SslPolicyErrors.None)
                    return true;

                if (sslPolicyErrors.HasFlag(System.Net.Security.SslPolicyErrors.RemoteCertificateChainErrors))
                {
                    if (chain != null)
                    {
                        foreach (var status in chain.ChainStatus)
                        {
                            // Ignorer uniquement les erreurs de révocation (fréquentes sur Windows)
                            if (status.Status == X509ChainStatusFlags.RevocationStatusUnknown ||
                                status.Status == X509ChainStatusFlags.OfflineRevocation)
                            {
                                continue;
                            }
                            return false;
                        }
                        return true;
                    }
                }

                return false;
            };

            if (string.IsNullOrWhiteSpace(username))
            {
                await client.ConnectAsync(host, port, SecureSocketOptions.None);
            }
            else
            {
                if (string.IsNullOrWhiteSpace(password))
                {
                    logger.LogError("Email:Username est défini mais Email:Password est vide.");
                    return false;
                }

                await client.ConnectAsync(host, port,
                    port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls);
                await client.AuthenticateAsync(username, password);
            }

            await client.SendAsync(message);
            await client.DisconnectAsync(true);

            logger.LogInformation("Email « {Subject} » envoyé à {Email} (SMTP {Host}:{Port})", subject, toEmail, host, port);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Échec de l'envoi de l'email à {Email}", toEmail);
            return false;
        }
    }

    /// <summary>
    /// Envoi via l'API Brevo (Sendinblue)
    /// </summary>
    private async Task<bool> SendViaBrevoApiAsync(string apiKey, string fromAddress, string fromName,
        string toEmail, string toName, string subject, string htmlBody)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.brevo.com/v3/smtp/email");
        request.Headers.Add("api-key", apiKey);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Content = JsonContent.Create(new
        {
            sender = new { name = fromName, email = fromAddress },
            to = new[] { new { email = toEmail, name = toName } },
            subject,
            htmlContent = htmlBody,
        });

        using var response = await Http.SendAsync(request);
        if (response.IsSuccessStatusCode) return true;

        logger.LogError("L'API Brevo a refusé l'email pour {Email} ({Status}) : {Body}",
            toEmail, (int)response.StatusCode, await response.Content.ReadAsStringAsync());
        return false;
    }

    // =====================================================================
    //  Emails
    // =====================================================================

    /// <summary>Email de bienvenue (création de compte)</summary>
    public Task<bool> SendWelcomeAsync(string toEmail, string fullName, string defaultPassword) =>
        SendAsync(toEmail, fullName, $"Bienvenue sur {AppName}", CredentialsTemplate(
            heading: "Bienvenue !",
            preheader: $"Votre compte {AppName} est prêt.",
            fullName: fullName,
            intro: $"Un compte vient d'être créé pour vous sur <b>{H(AppName)}</b>. Voici vos identifiants de connexion.",
            email: toEmail,
            password: defaultPassword));

    /// <summary>Email de réinitialisation de mot de passe</summary>
    public Task<bool> SendResetAsync(string toEmail, string fullName, string defaultPassword) =>
        SendAsync(toEmail, fullName, $"Votre mot de passe a été réinitialisé ({AppName})", CredentialsTemplate(
            heading: "Mot de passe réinitialisé",
            preheader: "Un administrateur a réinitialisé votre mot de passe.",
            fullName: fullName,
            intro: "Votre mot de passe a été réinitialisé par un administrateur. Utilisez les identifiants ci-dessous pour vous reconnecter.",
            email: toEmail,
            password: defaultPassword));

    /// <summary>Email de notification de nouvelle publication</summary>
    public Task<bool> SendPublicationAsync(
        string toEmail, string toName,
        string titre, string description,
        string auteurNom, DateTime datePublication,
        int publicationId)
    {
        var subject = $"[e-Babillard] {titre}";
        var html = PublicationTemplate(toName, titre, description, auteurNom, datePublication, publicationId);
        return SendAsync(toEmail, toName, subject, html);
    }

    /// <summary>Notification : l'emploi du temps d'une classe vient d'être publié</summary>
    public Task<bool> SendEmploiDuTempsPublieAsync(
        string toEmail, string toName,
        string classe, string annee,
        IReadOnlyList<EdtMailItem> creneaux, string auteurNom)
    {
        var subject = $"[Emploi du temps] {classe} — {annee}";
        var html = EmploiDuTempsTemplate(toName, classe, annee, creneaux, auteurNom);
        return SendAsync(toEmail, toName, subject, html);
    }

    /// <summary>
    /// Notifie tous les destinataires (5 envois en parallèle au maximum).
    /// Renvoie le nombre d'emails envoyés avec succès.
    /// </summary>
    public async Task<int> NotifyEmploiDuTempsPublieAsync(
        IEnumerable<(string Email, string Nom)> destinataires,
        string classe, string annee,
        IReadOnlyList<EdtMailItem> creneaux, string auteurNom)
    {
        var ok = 0;
        using var gate = new SemaphoreSlim(5);

        var tasks = destinataires
            .Where(d => !string.IsNullOrWhiteSpace(d.Email))
            .DistinctBy(d => d.Email.Trim().ToLowerInvariant())
            .Select(async d =>
            {
                await gate.WaitAsync();
                try
                {
                    if (await SendEmploiDuTempsPublieAsync(d.Email, d.Nom, classe, annee, creneaux, auteurNom))
                        Interlocked.Increment(ref ok);
                }
                finally { gate.Release(); }
            })
            .ToList();

        await Task.WhenAll(tasks);
        logger.LogInformation("Emploi du temps {Classe} {Annee} : {Ok} email(s) envoyé(s)", classe, annee, ok);
        return ok;
    }

    // =====================================================================
    //  Gabarits
    // =====================================================================

    private string EmploiDuTempsTemplate(
        string fullName, string classe, string annee,
        IReadOnlyList<EdtMailItem> creneaux, string auteurNom)
    {
        var url = $"{BaseUrl}/emploi-du-temps";
        var total = creneaux.Count;

        var jours = creneaux
            .OrderBy(c => OrdreIndex(c.Jour))
            .ThenBy(c => c.Debut, StringComparer.Ordinal)
            .Take(MaxLignesEmail)
            .GroupBy(c => c.Jour)
            .ToList();

        var affiches = jours.Sum(g => g.Count());
        var restants = total - affiches;

        // ----- Aperçu de la semaine -----
        var planning = new StringBuilder();
        foreach (var jour in jours)
        {
            planning.Append($"""
                <tr>
                  <td style="padding:18px 0 8px">
                    <span style="display:inline-block;background:{BrandSoft};color:{Brand};border-radius:999px;padding:3px 12px;
                                 font-size:11px;font-weight:700;letter-spacing:.08em;text-transform:uppercase">{H(jour.Key)}</span>
                  </td>
                </tr>
                """);

            foreach (var c in jour)
            {
                var couleur = MatiereColor(c.Matiere);
                var details = string.Join(" · ", new[] { c.Salle, c.Enseignant }
                    .Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => H(x)));
                var detailsHtml = details.Length == 0
                    ? ""
                    : "<div style=\"font-size:12px;color:" + Muted + ";margin-top:3px;line-height:1.45\">" + details + "</div>";

                planning.Append($"""
                    <tr>
                      <td style="padding:0 0 8px">
                        <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0"
                               style="border:1px solid {Line};border-radius:10px;background:#ffffff">
                          <tr>
                            <td width="5" style="width:5px;background:{couleur};border-radius:10px 0 0 10px;font-size:1px;line-height:1px">&nbsp;</td>
                            <td width="96" style="width:96px;padding:11px 8px 11px 14px;font-family:{Font};white-space:nowrap;vertical-align:top">
                              <div style="font-size:14px;font-weight:700;color:{Ink}">{H(c.Debut)}</div>
                              <div style="font-size:12px;color:{Muted};margin-top:2px">{H(c.Fin)}</div>
                            </td>
                            <td style="padding:11px 14px 11px 4px;font-family:{Font};vertical-align:top">
                              <div style="font-size:14px;font-weight:700;color:{Ink};line-height:1.35">{H(c.Matiere)}</div>
                              {detailsHtml}
                            </td>
                          </tr>
                        </table>
                      </td>
                    </tr>
                    """);
            }
        }

        var reste = restants > 0
            ? $"""
              <p style="margin:6px 0 0;font-size:13px;color:{Muted}">… et {restants} autre(s) créneau(x) à retrouver dans l'application.</p>
              """
            : "";

        var content = $"""
            {Greeting(fullName)}
            <p style="margin:0 0 22px;font-size:15px;line-height:1.6;color:{Ink}">
              Votre emploi du temps vient d'être <b>publié</b>. Voici un aperçu de votre semaine.
            </p>

            <!-- Bandeau classe -->
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0">
              <tr>
                <td style="background:{Brand};border-radius:12px;padding:20px 22px;font-family:{Font}">
                  <div style="font-size:11px;font-weight:700;letter-spacing:.1em;text-transform:uppercase;color:#c9d8f5">Classe</div>
                  <div style="font-size:21px;font-weight:700;line-height:1.3;color:#ffffff;margin:4px 0 0">{H(classe)}</div>
                  <div style="font-size:13px;color:#dbe6fb;margin-top:4px">Année académique {H(annee)}</div>
                </td>
              </tr>
            </table>

            <!-- Chiffres clés -->
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin-top:12px">
              <tr>
                <td width="50%" style="padding-right:6px">
                  <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0"
                         style="background:{Page};border:1px solid {Line};border-radius:10px">
                    <tr><td style="padding:12px 14px;font-family:{Font}">
                      <div style="font-size:22px;font-weight:700;color:{Ink};line-height:1.1">{total}</div>
                      <div style="font-size:12px;color:{Muted};margin-top:2px">Créneaux publiés</div>
                    </td></tr>
                  </table>
                </td>
                <td width="50%" style="padding-left:6px">
                  <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0"
                         style="background:{Page};border:1px solid {Line};border-radius:10px">
                    <tr><td style="padding:12px 14px;font-family:{Font}">
                      <div style="font-size:14px;font-weight:700;color:{Ink};line-height:1.45;padding-top:4px">{H(auteurNom)}</div>
                      <div style="font-size:12px;color:{Muted};margin-top:2px">Publié par</div>
                    </td></tr>
                  </table>
                </td>
              </tr>
            </table>

            <!-- Aperçu par jour -->
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin-top:6px">
              {planning}
            </table>
            {reste}

            {Button("Voir mon emploi du temps", url)}

            <p style="margin:24px 0 0;font-size:12px;line-height:1.6;color:{Muted}">
              Vous recevez cet email car vous êtes inscrit(e) dans cette classe sur <b>{H(AppName)}</b>.
              En cas d'ajustement ultérieur (report, remplacement, changement de salle), l'application reste la référence.
            </p>
            """;

        return Layout(
            eyebrow: "Emploi du temps",
            heading: "Emploi du temps publié",
            preheader: $"{classe} — {annee} : {total} créneau(x) publié(s).",
            content: content);
    }

    private string PublicationTemplate(
        string fullName, string titre, string description,
        string auteurNom, DateTime datePublication, int publicationId)
    {
        var urlPubli = $"{BaseUrl}/publications/{publicationId}";
        var dateStr = datePublication.ToString("dd/MM/yyyy à HH:mm");

        var content = $"""
            {Greeting(fullName)}
            <p style="margin:0 0 20px;font-size:15px;line-height:1.6;color:{Ink}">
              Une nouvelle publication vient d'être mise en ligne.
            </p>

            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0">
              <tr>
                <td style="background:{BrandSoft};border-left:4px solid {Brand};border-radius:8px;padding:18px 20px">
                  <div style="font-size:18px;font-weight:700;line-height:1.35;color:{Ink};margin:0 0 8px">{H(titre)}</div>
                  <div style="font-size:14px;line-height:1.65;color:#44506a">{Multiline(description)}</div>
                </td>
              </tr>
            </table>

            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin-top:20px">
              <tr>
                <td style="padding:8px 0;font-size:13px;color:{Muted};width:110px;border-bottom:1px solid {Line}">Publié par</td>
                <td style="padding:8px 0;font-size:14px;font-weight:600;color:{Ink};border-bottom:1px solid {Line}">{H(auteurNom)}</td>
              </tr>
              <tr>
                <td style="padding:8px 0;font-size:13px;color:{Muted}">Date</td>
                <td style="padding:8px 0;font-size:14px;font-weight:600;color:{Ink}">{H(dateStr)}</td>
              </tr>
            </table>

            {Button("Voir la publication", urlPubli)}

            <p style="margin:24px 0 0;font-size:12px;line-height:1.6;color:{Muted}">
              Vous recevez cet email car vous êtes destinataire de cette publication sur <b>{H(AppName)}</b>.
            </p>
            """;

        return Layout(
            eyebrow: "e-Babillard",
            heading: "Nouvelle publication",
            preheader: titre,
            content: content);
    }

    private string CredentialsTemplate(
        string heading, string preheader, string fullName, string intro, string email, string password)
    {
        var content = $"""
            {Greeting(fullName)}
            <p style="margin:0 0 20px;font-size:15px;line-height:1.6;color:{Ink}">{intro}</p>

            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0"
                   style="background:{Page};border:1px solid {Line};border-radius:10px">
              <tr>
                <td style="padding:16px 20px 6px;font-size:12px;font-weight:700;letter-spacing:.06em;text-transform:uppercase;color:{Muted}">Adresse email</td>
              </tr>
              <tr>
                <td style="padding:0 20px 14px;font-size:15px;font-weight:600;color:{Ink};word-break:break-all">{H(email)}</td>
              </tr>
              <tr>
                <td style="padding:0 20px"><div style="height:1px;background:{Line};line-height:1px;font-size:1px">&nbsp;</div></td>
              </tr>
              <tr>
                <td style="padding:14px 20px 6px;font-size:12px;font-weight:700;letter-spacing:.06em;text-transform:uppercase;color:{Muted}">Mot de passe</td>
              </tr>
              <tr>
                <td style="padding:0 20px 18px">
                  <span style="display:inline-block;background:#ffffff;border:1px dashed #b8c4dc;border-radius:6px;padding:8px 12px;
                               font-family:Consolas,'Courier New',monospace;font-size:16px;font-weight:700;letter-spacing:.04em;color:{Ink}">{H(password)}</span>
                </td>
              </tr>
            </table>

            {Button("Se connecter", LoginUrl)}

            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin-top:24px">
              <tr>
                <td style="background:#fff8e6;border:1px solid #f3dfa2;border-radius:8px;padding:12px 14px;font-size:13px;line-height:1.55;color:#7a5a00">
                  <b>Conseil de sécurité :</b> changez ce mot de passe depuis la page « Mon profil »
                  dès votre première connexion.
                </td>
              </tr>
            </table>
            """;

        return Layout(eyebrow: AppName, heading: heading, preheader: preheader, content: content);
    }



    private string Layout(string eyebrow, string heading, string preheader, string content) => $"""
        <!DOCTYPE html>
        <html lang="fr">
        <head>
          <meta charset="utf-8">
          <meta name="viewport" content="width=device-width,initial-scale=1">
          <meta name="color-scheme" content="light">
          <meta name="supported-color-schemes" content="light">
          <title>{H(heading)}</title>
        </head>
        <body style="margin:0;padding:0;background:{Page};font-family:{Font};-webkit-text-size-adjust:100%">
          <div style="display:none;max-height:0;overflow:hidden;opacity:0;color:transparent;font-size:1px;line-height:1px">
            {H(preheader)}&nbsp;&zwnj;&nbsp;&zwnj;&nbsp;&zwnj;&nbsp;&zwnj;
          </div>

          <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" bgcolor="{Page}" style="background:{Page}">
            <tr>
              <td align="center" style="padding:32px 16px">

                <table role="presentation" width="560" cellpadding="0" cellspacing="0" border="0" style="width:100%;max-width:560px">

                  <!-- Marque -->
                  <tr>
                    <td align="center" style="padding:0 0 18px">
                      <table role="presentation" cellpadding="0" cellspacing="0" border="0">
                        <tr>
                          <td style="width:36px;height:36px;background:{Brand};border-radius:10px;text-align:center;
                                     font-size:18px;font-weight:700;color:#ffffff;font-family:{Font}" width="36" height="36">{H(Initial(AppName))}</td>
                          <td style="padding-left:10px;font-size:18px;font-weight:700;color:{Ink};font-family:{Font}">{H(AppName)}</td>
                        </tr>
                      </table>
                    </td>
                  </tr>

                  <!-- Carte -->
                  <tr>
                    <td style="background:#ffffff;border:1px solid {Line};border-radius:16px;overflow:hidden">
                      <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0">
                        <tr><td style="height:5px;background:{Brand};line-height:5px;font-size:5px" height="5">&nbsp;</td></tr>
                        <tr>
                          <td style="padding:32px 32px 28px;font-family:{Font}">
                            <div style="font-size:12px;font-weight:700;letter-spacing:.08em;text-transform:uppercase;color:{Brand};margin:0 0 6px">{H(eyebrow)}</div>
                            <h1 style="margin:0 0 20px;font-size:24px;line-height:1.25;font-weight:700;color:{Ink}">{H(heading)}</h1>
                            {content}
                          </td>
                        </tr>
                      </table>
                    </td>
                  </tr>

                  <!-- Pied -->
                  <tr>
                    <td align="center" style="padding:20px 12px 0;font-family:{Font};font-size:12px;line-height:1.6;color:{Muted}">
                      Cet email a été envoyé automatiquement par <b>{H(AppName)}</b>.<br>
                      Merci de ne pas y répondre.<br>
                      © {DateTime.UtcNow.Year} {H(AppName)}
                    </td>
                  </tr>

                </table>
              </td>
            </tr>
          </table>
        </body>
        </html>
        """;

    private static string Greeting(string fullName) =>
        $"""<p style="margin:0 0 12px;font-size:15px;line-height:1.6;color:{Ink}">Bonjour <b>{H(fullName)}</b>,</p>""";

    private static string Button(string label, string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return "";
        return $"""
            <table role="presentation" cellpadding="0" cellspacing="0" border="0" style="margin-top:26px">
              <tr>
                <td align="center" bgcolor="{Brand}" style="background:{Brand};border-radius:10px">
                  <a href="{H(url)}" target="_blank"
                     style="display:inline-block;padding:13px 28px;font-family:{Font};font-size:15px;font-weight:700;
                            color:#ffffff;text-decoration:none;border-radius:10px">{H(label)}</a>
                </td>
              </tr>
            </table>
            """;
    }

    private static string H(string? value) => WebUtility.HtmlEncode(value ?? "");

    private static string Multiline(string? value) =>
        H(value).Replace("\r\n", "\n").Replace("\n", "<br>");

    private static string Initial(string name) =>
        string.IsNullOrWhiteSpace(name) ? "E" : name.Trim()[..1].ToUpperInvariant();

    private static int OrdreIndex(string jour)
    {
        var i = Array.FindIndex(OrdreJours, j => j.Equals(jour, StringComparison.OrdinalIgnoreCase));
        return i < 0 ? int.MaxValue : i;
    }

  
    private static string MatiereColor(string? matiere)
    {
        var h = 17;
        foreach (var ch in matiere ?? "") h = unchecked(h * 31 + ch);
        var hue = Math.Abs(h % 360);
        return HslToHex(hue, 0.60, 0.45);
    }

    private static string HslToHex(double h, double s, double l)
    {
        var c = (1 - Math.Abs(2 * l - 1)) * s;
        var x = c * (1 - Math.Abs(h / 60 % 2 - 1));
        var m = l - c / 2;
        (double r, double g, double b) = h switch
        {
            < 60 => (c, x, 0d),
            < 120 => (x, c, 0d),
            < 180 => (0d, c, x),
            < 240 => (0d, x, c),
            < 300 => (x, 0d, c),
            _ => (c, 0d, x)
        };
        static int B(double v) => (int)Math.Round(v * 255);
        return $"#{B(r + m):x2}{B(g + m):x2}{B(b + m):x2}";
    }
}