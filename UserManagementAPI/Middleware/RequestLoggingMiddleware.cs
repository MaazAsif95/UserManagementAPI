using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace UserManagementAPI.Middleware
{
    // Logs each request to a daily file under Logs directory.
    public class RequestLoggingMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<RequestLoggingMiddleware> _logger;

        public RequestLoggingMiddleware(RequestDelegate next, IWebHostEnvironment env, ILogger<RequestLoggingMiddleware> logger)
        {
            _next = next;
            _env = env;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            var start = DateTime.UtcNow;
            int statusCode = 0;
            Exception? exThrown = null;

            try
            {
                await _next(context);
                statusCode = context.Response?.StatusCode ?? 0;
            }
            catch (Exception ex)
            {
                exThrown = ex;
                statusCode = 500;
                // rethrow after logging
                throw;
            }
            finally
            {
                try
                {
                    var end = DateTime.UtcNow;
                    var elapsed = end - start;

                    var method = context.Request?.Method ?? "-";
                    var path = context.Request?.Path + context.Request?.QueryString;
                    var timestamp = end.ToString("o");

                    var line = new StringBuilder();
                    line.Append(timestamp);
                    line.Append(' ');
                    line.Append(method);
                    line.Append(' ');
                    line.Append(path);
                    line.Append(' ');
                    line.Append(statusCode);
                    line.Append(' ');
                    line.Append(elapsed.TotalMilliseconds.ToString("0"));
                    line.Append("ms");
                    if (exThrown is not null)
                    {
                        line.Append(' ');
                        line.Append("ERROR:");
                        line.Append(exThrown.Message);
                    }

                    var logsDir = Path.Combine(_env.ContentRootPath, "Logs");
                    if (!Directory.Exists(logsDir)) Directory.CreateDirectory(logsDir);

                    var fileName = DateTime.UtcNow.ToString("yyyy-MM-dd") + ".log";
                    var filePath = Path.Combine(logsDir, fileName);

                    // Append line with newline
                    await File.AppendAllTextAsync(filePath, line.ToString() + Environment.NewLine);
                }
                catch (Exception logEx)
                {
                    // Ensure logging issues don't break the request pipeline
                    _logger.LogError(logEx, "Failed to write request log");
                }
            }
        }
    }
}
