using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace ECampus.TextBook.API.Filters;

public class AuthorizeRoleAttribute : Attribute, IAuthorizationFilter
{
    private readonly string[] _roles;

    public AuthorizeRoleAttribute(params string[] roles)
    {
        _roles = roles;
    }

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var user = context.HttpContext.User;

        if (user.Identity == null || !user.Identity.IsAuthenticated)
        {
            context.Result = new JsonResult(new { message = "Non authentifié." })
            {
                StatusCode = 401
            };
            return;
        }

        var userRole = user.FindFirst(ClaimTypes.Role)?.Value;

        if (userRole != null && _roles.Contains(userRole))
        {
            return;
        }

        context.Result = new JsonResult(new { message = "Accès refusé. Rôle non autorisé." })
        {
            StatusCode = 403
        };
    }
}