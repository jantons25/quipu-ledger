namespace Quipu.Api;

public static class Consola
{
    /// <summary>Sirve la consola web compilada y limita lo que una página puede cargar.</summary>
    public static void UsarConsola(this WebApplication app)
    {
        app.Use((http, siguiente) =>
        {
            var encabezados = http.Response.Headers;
            encabezados.XContentTypeOptions = "nosniff";
            encabezados["Referrer-Policy"] = "no-referrer";
            // La página de documentación trae su propio código en línea.
            if (!http.Request.Path.StartsWithSegments("/docs"))
            {
                encabezados.ContentSecurityPolicy =
                    "default-src 'self'; style-src 'self' 'unsafe-inline'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
            }

            return siguiente(http);
        });
        app.UseDefaultFiles();
        app.UseStaticFiles();
    }
}
