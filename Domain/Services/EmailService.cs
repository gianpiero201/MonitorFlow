using MonitorFlow.Api.Services.Interfaces;

namespace MonitorFlow.Domain.Services
{
    public class EmailService : IEmailService
    {
        private readonly ILogger<EmailService> _logger;
        private readonly IConfiguration _configuration;
        private readonly string _baseUrl;

        public EmailService(ILogger<EmailService> logger, IConfiguration configuration)
        {
            _logger = logger;
            _configuration = configuration;
            _baseUrl = _configuration["AppSettings:BaseUrl"] ?? "http://localhost:3000";
        }

        public async Task SendEmailVerificationAsync(string email, string token)
        {
            try
            {
                var verificationLink = $"{_baseUrl}/verify-email?email={Uri.EscapeDataString(email)}&token={Uri.EscapeDataString(token)}";

                var subject = "Verify your email address - MonitorFlow";
                var body = $@"
                    <html>
                    <body style='font-family: Arial, sans-serif; max-width: 600px; margin: 0 auto;'>
                        <div style='background: #f8f9fa; padding: 20px; text-align: center;'>
                            <h1 style='color: #333; margin: 0;'>MonitorFlow</h1>
                        </div>
                        
                        <div style='padding: 30px 20px;'>
                            <h2 style='color: #333; margin-bottom: 20px;'>Verify Your Email Address</h2>
                            
                            <p style='color: #666; line-height: 1.6; margin-bottom: 25px;'>
                                Thank you for signing up for MonitorFlow! To complete your registration, 
                                please verify your email address by clicking the button below.
                            </p>
                            
                            <div style='text-align: center; margin: 30px 0;'>
                                <a href='{verificationLink}' 
                                   style='background: #007bff; color: white; padding: 12px 30px; 
                                          text-decoration: none; border-radius: 5px; display: inline-block;
                                          font-weight: bold;'>
                                    Verify Email Address
                                </a>
                            </div>
                            
                            <p style='color: #666; line-height: 1.6; font-size: 14px;'>
                                If you didn't create an account with MonitorFlow, you can safely ignore this email.
                            </p>
                            
                            <p style='color: #666; line-height: 1.6; font-size: 14px;'>
                                If the button doesn't work, copy and paste this link into your browser:<br>
                                <a href='{verificationLink}' style='color: #007bff; word-break: break-all;'>{verificationLink}</a>
                            </p>
                        </div>
                        
                        <div style='background: #f8f9fa; padding: 20px; text-align: center; color: #666; font-size: 12px;'>
                            <p>© 2024 MonitorFlow. All rights reserved.</p>
                        </div>
                    </body>
                    </html>";

                await SendEmailAsync(email, subject, body);
                _logger.LogInformation("Email verification sent to: {Email}", email);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send email verification to: {Email}", email);
                throw;
            }
        }

        public async Task SendPasswordResetAsync(string email, string token)
        {
            try
            {
                var resetLink = $"{_baseUrl}/reset-password?email={Uri.EscapeDataString(email)}&token={Uri.EscapeDataString(token)}";

                var subject = "Reset your password - MonitorFlow";
                var body = $@"
                    <html>
                    <body style='font-family: Arial, sans-serif; max-width: 600px; margin: 0 auto;'>
                        <div style='background: #f8f9fa; padding: 20px; text-align: center;'>
                            <h1 style='color: #333; margin: 0;'>MonitorFlow</h1>
                        </div>
                        
                        <div style='padding: 30px 20px;'>
                            <h2 style='color: #333; margin-bottom: 20px;'>Reset Your Password</h2>
                            
                            <p style='color: #666; line-height: 1.6; margin-bottom: 25px;'>
                                We received a request to reset the password for your MonitorFlow account. 
                                Click the button below to create a new password.
                            </p>
                            
                            <div style='text-align: center; margin: 30px 0;'>
                                <a href='{resetLink}' 
                                   style='background: #dc3545; color: white; padding: 12px 30px; 
                                          text-decoration: none; border-radius: 5px; display: inline-block;
                                          font-weight: bold;'>
                                    Reset Password
                                </a>
                            </div>
                            
                            <p style='color: #666; line-height: 1.6; font-size: 14px;'>
                                This password reset link will expire in 15 minutes for security reasons.
                            </p>
                            
                            <p style='color: #666; line-height: 1.6; font-size: 14px;'>
                                If you didn't request a password reset, you can safely ignore this email.
                            </p>
                            
                            <p style='color: #666; line-height: 1.6; font-size: 14px;'>
                                If the button doesn't work, copy and paste this link into your browser:<br>
                                <a href='{resetLink}' style='color: #dc3545; word-break: break-all;'>{resetLink}</a>
                            </p>
                        </div>
                        
                        <div style='background: #f8f9fa; padding: 20px; text-align: center; color: #666; font-size: 12px;'>
                            <p>© 2024 MonitorFlow. All rights reserved.</p>
                        </div>
                    </body>
                    </html>";

                await SendEmailAsync(email, subject, body);
                _logger.LogInformation("Password reset email sent to: {Email}", email);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send password reset email to: {Email}", email);
                throw;
            }
        }

        public async Task SendWelcomeEmailAsync(string email, string displayName)
        {
            try
            {
                var dashboardLink = $"{_baseUrl}/dashboard";

                var subject = "Welcome to MonitorFlow!";
                var body = $@"
                    <html>
                    <body style='font-family: Arial, sans-serif; max-width: 600px; margin: 0 auto;'>
                        <div style='background: #f8f9fa; padding: 20px; text-align: center;'>
                            <h1 style='color: #333; margin: 0;'>MonitorFlow</h1>
                        </div>
                        
                        <div style='padding: 30px 20px;'>
                            <h2 style='color: #333; margin-bottom: 20px;'>Welcome to MonitorFlow, {displayName}!</h2>
                            
                            <p style='color: #666; line-height: 1.6; margin-bottom: 25px;'>
                                Thank you for joining MonitorFlow! We're excited to help you monitor and analyze 
                                your application logs with powerful tools and real-time insights.
                            </p>
                            
                            <div style='background: #e3f2fd; padding: 20px; border-radius: 5px; margin: 25px 0;'>
                                <h3 style='color: #1565c0; margin-top: 0;'>Getting Started</h3>
                                <ul style='color: #666; line-height: 1.6; padding-left: 20px;'>
                                    <li>Set up your first log source</li>
                                    <li>Create alert rules for important events</li>
                                    <li>Monitor your endpoints and APIs</li>
                                    <li>Explore the dashboard for insights</li>
                                </ul>
                            </div>
                            
                            <div style='text-align: center; margin: 30px 0;'>
                                <a href='{dashboardLink}' 
                                   style='background: #28a745; color: white; padding: 12px 30px; 
                                          text-decoration: none; border-radius: 5px; display: inline-block;
                                          font-weight: bold;'>
                                    Go to Dashboard
                                </a>
                            </div>
                            
                            <p style='color: #666; line-height: 1.6; font-size: 14px;'>
                                If you have any questions, feel free to reach out to our support team.
                            </p>
                        </div>
                        
                        <div style='background: #f8f9fa; padding: 20px; text-align: center; color: #666; font-size: 12px;'>
                            <p>© 2024 MonitorFlow. All rights reserved.</p>
                        </div>
                    </body>
                    </html>";

                await SendEmailAsync(email, subject, body);
                _logger.LogInformation("Welcome email sent to: {Email}", email);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send welcome email to: {Email}", email);
                throw;
            }
        }

        public async Task SendPasswordChangedNotificationAsync(string email)
        {
            try
            {
                var subject = "Password Changed - MonitorFlow";
                var body = $@"
                    <html>
                    <body style='font-family: Arial, sans-serif; max-width: 600px; margin: 0 auto;'>
                        <div style='background: #f8f9fa; padding: 20px; text-align: center;'>
                            <h1 style='color: #333; margin: 0;'>MonitorFlow</h1>
                        </div>
                        
                        <div style='padding: 30px 20px;'>
                            <h2 style='color: #333; margin-bottom: 20px;'>Password Changed</h2>
                            
                            <p style='color: #666; line-height: 1.6; margin-bottom: 25px;'>
                                Your MonitorFlow account password has been successfully changed.
                            </p>
                            
                            <div style='background: #d4edda; padding: 15px; border-radius: 5px; margin: 25px 0; border-left: 4px solid #28a745;'>
                                <p style='color: #155724; margin: 0; font-weight: bold;'>
                                    ✓ Your password has been updated successfully
                                </p>
                            </div>
                            
                            <p style='color: #666; line-height: 1.6; font-size: 14px;'>
                                If you did not make this change, please contact our support team immediately.
                            </p>
                        </div>
                        
                        <div style='background: #f8f9fa; padding: 20px; text-align: center; color: #666; font-size: 12px;'>
                            <p>© 2024 MonitorFlow. All rights reserved.</p>
                        </div>
                    </body>
                    </html>";

                await SendEmailAsync(email, subject, body);
                _logger.LogInformation("Password changed notification sent to: {Email}", email);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send password changed notification to: {Email}", email);
                throw;
            }
        }

        public async Task SendLoginNotificationAsync(string email, string ipAddress, string userAgent)
        {
            try
            {
                var subject = "New Login - MonitorFlow";
                var body = $@"
                    <html>
                    <body style='font-family: Arial, sans-serif; max-width: 600px; margin: 0 auto;'>
                        <div style='background: #f8f9fa; padding: 20px; text-align: center;'>
                            <h1 style='color: #333; margin: 0;'>MonitorFlow</h1>
                        </div>
                        
                        <div style='padding: 30px 20px;'>
                            <h2 style='color: #333; margin-bottom: 20px;'>New Login Detected</h2>
                            
                            <p style='color: #666; line-height: 1.6; margin-bottom: 25px;'>
                                We detected a new login to your MonitorFlow account.
                            </p>
                            
                            <div style='background: #f8f9fa; padding: 20px; border-radius: 5px; margin: 25px 0;'>
                                <p style='color: #666; margin: 5px 0;'><strong>Time:</strong> {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC</p>
                                <p style='color: #666; margin: 5px 0;'><strong>IP Address:</strong> {ipAddress}</p>
                                <p style='color: #666; margin: 5px 0;'><strong>Device:</strong> {userAgent}</p>
                            </div>
                            
                            <p style='color: #666; line-height: 1.6; font-size: 14px;'>
                                If this was you, no action is needed. If you don't recognize this login, 
                                please change your password immediately and contact our support team.
                            </p>
                        </div>
                        
                        <div style='background: #f8f9fa; padding: 20px; text-align: center; color: #666; font-size: 12px;'>
                            <p>© 2024 MonitorFlow. All rights reserved.</p>
                        </div>
                    </body>
                    </html>";

                await SendEmailAsync(email, subject, body);
                _logger.LogInformation("Login notification sent to: {Email}", email);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send login notification to: {Email}", email);
                throw;
            }
        }

        private async Task SendEmailAsync(string to, string subject, string body)
        {
            // TODO: Implement actual email sending using your preferred email service
            // Examples: SendGrid, Amazon SES, SMTP, etc.

            // For now, we'll just log the email content (development/testing)
            if (_configuration.GetValue<bool>("EmailSettings:LogToConsole", true))
            {
                _logger.LogInformation("Email would be sent to {To} with subject: {Subject}", to, subject);
                _logger.LogDebug("Email body: {Body}", body);
            }

            // Simulate async operation
            await Task.Delay(100);

            // Example implementation with SendGrid:
            /*
            var apiKey = _configuration["EmailSettings:SendGridApiKey"];
            var client = new SendGridClient(apiKey);
            
            var from = new EmailAddress(_configuration["EmailSettings:FromEmail"], "MonitorFlow");
            var toEmail = new EmailAddress(to);
            
            var msg = MailHelper.CreateSingleEmail(from, toEmail, subject, "", body);
            var response = await client.SendEmailAsync(msg);
            
            if (response.StatusCode != System.Net.HttpStatusCode.Accepted)
            {
                throw new InvalidOperationException($"Failed to send email. Status: {response.StatusCode}");
            }
            */

            // Example implementation with SMTP:
            /*
            using var smtpClient = new SmtpClient(_configuration["EmailSettings:SmtpHost"])
            {
                Port = int.Parse(_configuration["EmailSettings:SmtpPort"]),
                Credentials = new NetworkCredential(
                    _configuration["EmailSettings:SmtpUsername"], 
                    _configuration["EmailSettings:SmtpPassword"]),
                EnableSsl = true,
            };

            var mailMessage = new MailMessage
            {
                From = new MailAddress(_configuration["EmailSettings:FromEmail"], "MonitorFlow"),
                Subject = subject,
                Body = body,
                IsBodyHtml = true,
            };
            
            mailMessage.To.Add(to);
            await smtpClient.SendMailAsync(mailMessage);
            */
        }
    }
}
