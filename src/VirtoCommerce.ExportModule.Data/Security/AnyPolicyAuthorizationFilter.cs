using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;

namespace VirtoCommerce.ExportModule.Data.Security
{
    /// <summary>
    /// Implements authorization for several policies, given to action by <see cref="AuthorizeAnyAttribute"/>.
    /// The user is authorized if any of the policies succeeds.
    /// Policies that are not registered (for example, a permission of a module that is not installed) are skipped.
    /// </summary>
    public class AnyPolicyAuthorizationFilter : IAsyncAuthorizationFilter
    {
        private readonly IAuthorizationService _authorizationService;
        private readonly IAuthorizationPolicyProvider _policyProvider;

        public AnyPolicyAuthorizationFilter(IAuthorizationService authorizationService, IAuthorizationPolicyProvider policyProvider)
        {
            _authorizationService = authorizationService;
            _policyProvider = policyProvider;
        }

        public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
        {
            var policyNames = GetActionPolicies(context);
            if (policyNames.Length == 0)
            {
                return;
            }

            var user = context.HttpContext.User;

            foreach (var policyName in policyNames)
            {
                // IAuthorizationService.AuthorizeAsync(user, policyName) throws for an unknown policy,
                // so resolve the policy first and skip the ones nobody registered.
                var policy = await _policyProvider.GetPolicyAsync(policyName);
                if (policy == null)
                {
                    continue;
                }

                var result = await _authorizationService.AuthorizeAsync(user, policy);
                if (result.Succeeded)
                {
                    return;
                }
            }

            context.Result = new ForbidResult();
        }

        /// <summary>
        /// Getting action policy names given by <see cref="AuthorizeAnyAttribute"/>.
        /// </summary>
        private static string[] GetActionPolicies(AuthorizationFilterContext context)
        {
            if (context.ActionDescriptor is ControllerActionDescriptor controllerActionDescriptor)
            {
                var authorizeAnyAttribute = controllerActionDescriptor.MethodInfo
                    .GetCustomAttributes(typeof(AuthorizeAnyAttribute), true)
                    .Cast<AuthorizeAnyAttribute>()
                    .FirstOrDefault();

                if (authorizeAnyAttribute?.Policies != null)
                {
                    return authorizeAnyAttribute.Policies;
                }
            }

            return [];
        }
    }
}
