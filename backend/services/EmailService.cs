using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography.X509Certificates;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace Backend.Services;

public class EmailService(IConfiguration config, ILogger<EmailService> logger)
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };

    private string AppName => config["App:Name"] ?? "E-Campus";
    private string LoginUrl => config["App:LoginUrl"] ?? "";

    /// <summary>
    /// Envoie un email via Brevo (API) ou SMTP. Renvoie false en cas d'échec.
    /// </summary>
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

            // ✅ Contourne le bug Windows/MailKit : erreur de révocation de certificat
            client.ServerCertificateValidationCallback = (sender, certificate, chain, sslPolicyErrors) =>
            {
                // Aucun problème SSL
                if (sslPolicyErrors == System.Net.Security.SslPolicyErrors.None)
                    return true;

                // Erreurs de chaîne de certificats
                if (sslPolicyErrors.HasFlag(System.Net.Security.SslPolicyErrors.RemoteCertificateChainErrors))
                {
                    if (chain != null)
                    {
                        foreach (var status in chain.ChainStatus)
                        {
                            // Ignorer uniquement les erreurs de révocation (fréquentes sur Windows)
                            if (status.Status == X509ChainStatusFlags.RevocationStatusUnknown ||
                                status.Status == X509ChainStatusFlags.OfflineRevocation ||
                                status.Status == X509ChainStatusFlags.RevocationStatusUnknown)
                            {
                                continue;
                            }
                            // Toute autre erreur de certificat → refuser
                            return false;
                        }
                        return true;
                    }
                }

                // Autres erreurs SSL → refuser par sécurité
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

    /// <summary>
    /// Email de bienvenue (création de compte)
    /// </summary>
    public Task<bool> SendWelcomeAsync(string toEmail, string fullName, string defaultPassword) =>
        SendAsync(toEmail, fullName, $"Bienvenue sur {AppName}", Template(
            fullName,
            $"Un compte a été créé pour vous sur <b>{WebUtility.HtmlEncode(AppName)}</b>.",
            toEmail, defaultPassword));

    /// <summary>
    /// Email de réinitialisation de mot de passe
    /// </summary>
    public Task<bool> SendResetAsync(string toEmail, string fullName, string defaultPassword) =>
        SendAsync(toEmail, fullName, $"Votre mot de passe a été réinitialisé ({AppName})", Template(
            fullName,
            "Votre mot de passe a été réinitialisé par un administrateur.",
            toEmail, defaultPassword));

    /// <summary>
    /// Email de notification de nouvelle publication
    /// </summary>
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

    /// <summary>
    /// Template HTML pour les notifications de publication
    /// </summary>
    private string PublicationTemplate(
        string fullName, string titre, string description,
        string auteurNom, DateTime datePublication, int publicationId)
    {
        var urlPubli = $"{LoginUrl.TrimEnd('/')}/publications/{publicationId}";
        var dateStr = datePublication.ToString("dd/MM/yyyy à HH:mm");

        return $"""
        <div style="font-family:Arial,sans-serif;max-width:600px;margin:auto;background:#f9f9f9;padding:20px">
          <div style="background:#2c3e50;color:white;padding:15px 20px;border-radius:8px 8px 0 0">
            <h2 style="margin:0">📢 Nouvelle publication</h2>
          </div>
          <div style="background:white;padding:20px;border-radius:0 0 8px 8px;border:1px solid #eee;border-top:none">
            <p>Bonjour <b>{WebUtility.HtmlEncode(fullName)}</b>,</p>

            <div style="background:#f4f8fb;border-left:4px solid #3498db;padding:15px;margin:15px 0;border-radius:4px">
              <h3 style="margin:0 0 10px 0;color:#2c3e50">{WebUtility.HtmlEncode(titre)}</h3>
              <p style="margin:0;color:#555">{WebUtility.HtmlEncode(description)}</p>
            </div>

            <table style="width:100%;font-size:14px;color:#666;margin-top:15px">
              <tr><td><b>Publié par :</b></td><td>{WebUtility.HtmlEncode(auteurNom)}</td></tr>
              <tr><td><b>Date :</b></td><td>{dateStr}</td></tr>
            </table>

            <p style="margin-top:25px">
              <a href="{WebUtility.HtmlEncode(urlPubli)}"
                 style="display:inline-block;background:#3498db;color:white;padding:12px 24px;
                        text-decoration:none;border-radius:5px;font-weight:bold">
                Voir la publication
              </a>
            </p>

            <p style="color:#999;font-size:12px;margin-top:25px;border-top:1px solid #eee;padding-top:15px">
              Vous recevez cet email car vous êtes destinataire de cette publication sur
              <b>{WebUtility.HtmlEncode(AppName)}</b>.
              <br>Cet email est envoyé automatiquement, merci de ne pas y répondre.
            </p>
          </div>
        </div>
        """;
    }

    /// <summary>
    /// Template HTML pour les emails de bienvenue et réinitialisation
    /// </summary>
    private string Template(string fullName, string intro, string email, string password) => $"""
        <div style="font-family:Arial,sans-serif;max-width:480px;margin:auto">
          <p>Bonjour {WebUtility.HtmlEncode(fullName)},</p>
          <p>{intro}</p>
          <table style="background:#f4f4f4;padding:12px;border-radius:6px">
            <tr><td>Email :</td><td><b>{WebUtility.HtmlEncode(email)}</b></td></tr>
            <tr><td>Mot de passe :</td><td><b>{WebUtility.HtmlEncode(password)}</b></td></tr>
          </table>
          <p><a href="{WebUtility.HtmlEncode(LoginUrl)}">Se connecter</a></p>
          <p style="color:#555;font-size:13px">Nous vous conseillons de changer ce mot de passe
          depuis la page « Mon profil » après votre première connexion.</p>
        </div>
        """;
}