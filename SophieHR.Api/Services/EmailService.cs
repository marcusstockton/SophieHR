using System.Net;
using System.Net.Mail;

namespace SophieHR.Api.Services
{
    public interface IEmailSender
    {
        Task SendEmailAsync(string email, string subject, string htmlMessage);
    }

    public class EmailService : IEmailSender
    {
        private readonly ILogger<EmailService> _logger;
        private readonly IWebHostEnvironment _environment;
        private readonly IConfiguration _configuration;

        public EmailService(ILogger<EmailService> logger, IWebHostEnvironment env, IConfiguration configuration)
        {
            _logger = logger;
            _environment = env;
            _configuration = configuration;
        }

        public async Task SendEmailAsync(string email, string subject, string htmlMessage)
        {
            _logger.LogInformation($"{nameof(SendEmailAsync)} Sending email to {{EmailAddress}}", email);
            var inDevelopment = _environment.IsDevelopment();
            var smtpHost = _configuration["SMTP_HOST"];
            if (string.IsNullOrWhiteSpace(smtpHost) && inDevelopment)
            {
                var inContainer = string.Equals(Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER"), "true", StringComparison.OrdinalIgnoreCase);
                smtpHost = inContainer ? "smtp4dev" : "localhost";
            }
            if (string.IsNullOrWhiteSpace(smtpHost))
            {
                throw new InvalidOperationException("SMTP_HOST must be configured before sending email.");
            }

            var smtpPortText = _configuration["SMTP_PORT"];
            var defaultPort = string.Equals(Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER"), "true", StringComparison.OrdinalIgnoreCase) ? 25 : 5025;
            if (!int.TryParse(smtpPortText, out var smtpPort) && inDevelopment)
            {
                smtpPort = defaultPort;
            }
            if (smtpPort is < 1 or > 65535)
            {
                throw new InvalidOperationException("SMTP_PORT must be a valid TCP port.");
            }

            var fromAddress = _configuration["SMTP_FROM"];
            if (string.IsNullOrWhiteSpace(fromAddress) && inDevelopment)
            {
                fromAddress = "no-reply@localhost";
            }
            if (string.IsNullOrWhiteSpace(fromAddress))
            {
                throw new InvalidOperationException("SMTP_FROM must be configured before sending email.");
            }

            using var mail = new MailMessage
            {
                From = new MailAddress(fromAddress),
                Subject = subject,
                Body = htmlMessage
            };
            mail.To.Add(email);

            _logger.LogInformation("Sending email to {EmailAddress} via SMTP host {SmtpHost} on port {SmtpPort}", email, smtpHost, smtpPort);
            try
            {
                using var smtp = new SmtpClient(smtpHost, smtpPort)
                {
                    EnableSsl = _configuration.GetValue<bool>("SMTP_USE_SSL"),
                    DeliveryMethod = SmtpDeliveryMethod.Network,
                    UseDefaultCredentials = false
                };

                var user = _configuration["SMTP_USER"];
                var pass = _configuration["SMTP_PASS"];
                if (!string.IsNullOrWhiteSpace(user) || !string.IsNullOrWhiteSpace(pass))
                {
                    if (string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(pass))
                    {
                        throw new InvalidOperationException("Both SMTP_USER and SMTP_PASS must be configured together.");
                    }
                    smtp.Credentials = new NetworkCredential(user, pass);
                }

                await smtp.SendMailAsync(mail);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send email to {Email}", email);
                throw;
            }
        }
    }
}