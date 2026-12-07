using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Moq;
using VirtoCommerce.ExportModule.Data.Security;
using Xunit;

namespace VirtoCommerce.ExportModule.Tests
{
    public class AnyPolicyAuthorizationFilterTests
    {
        private const string UnregisteredPolicy = "platform:export";
        private const string RegisteredPolicy = "export:download";
        private const string OtherRegisteredPolicy = "other:permission";

        [Fact]
        public async Task UnregisteredFirstPolicy_UserHasSecondPolicy_Authorized()
        {
            var context = CreateContext(nameof(TestActions.UnregisteredThenRegistered));
            var filter = CreateFilter(grantedPolicies: [RegisteredPolicy]);

            await filter.OnAuthorizationAsync(context);

            Assert.Null(context.Result);
        }

        [Fact]
        public async Task UnregisteredFirstPolicy_UserHasNoPolicy_Forbidden()
        {
            var context = CreateContext(nameof(TestActions.UnregisteredThenRegistered));
            var filter = CreateFilter(grantedPolicies: []);

            await filter.OnAuthorizationAsync(context);

            Assert.IsType<ForbidResult>(context.Result);
        }

        [Fact]
        public async Task UserHasFirstPolicyOnly_Authorized()
        {
            var context = CreateContext(nameof(TestActions.TwoRegistered));
            var filter = CreateFilter(grantedPolicies: [OtherRegisteredPolicy]);

            await filter.OnAuthorizationAsync(context);

            Assert.Null(context.Result);
        }

        [Fact]
        public async Task AllPoliciesUnregistered_Forbidden()
        {
            var context = CreateContext(nameof(TestActions.OnlyUnregistered));
            var filter = CreateFilter(grantedPolicies: []);

            await filter.OnAuthorizationAsync(context);

            Assert.IsType<ForbidResult>(context.Result);
        }

        [Fact]
        public async Task NoAuthorizeAnyAttribute_NotChecked()
        {
            var context = CreateContext(nameof(TestActions.NoAttribute));
            var filter = CreateFilter(grantedPolicies: []);

            await filter.OnAuthorizationAsync(context);

            Assert.Null(context.Result);
        }

        private static AnyPolicyAuthorizationFilter CreateFilter(string[] grantedPolicies)
        {
            var policies = new Dictionary<string, AuthorizationPolicy>
            {
                [RegisteredPolicy] = CreatePolicy(RegisteredPolicy),
                [OtherRegisteredPolicy] = CreatePolicy(OtherRegisteredPolicy),
            };

            var policyProvider = new Mock<IAuthorizationPolicyProvider>();
            policyProvider
                .Setup(x => x.GetPolicyAsync(It.IsAny<string>()))
                .ReturnsAsync((string name) => policies.GetValueOrDefault(name));

            var authorizationService = new Mock<IAuthorizationService>();
            authorizationService
                .Setup(x => x.AuthorizeAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<object>(), It.IsAny<IEnumerable<IAuthorizationRequirement>>()))
                .ReturnsAsync((ClaimsPrincipal _, object _, IEnumerable<IAuthorizationRequirement> requirements) =>
                {
                    foreach (var requirement in requirements)
                    {
                        if (requirement is ClaimsAuthorizationRequirement claimRequirement &&
                            claimRequirement.AllowedValues != null &&
                            claimRequirement.AllowedValues.Any(grantedPolicies.Contains))
                        {
                            return AuthorizationResult.Success();
                        }
                    }

                    return AuthorizationResult.Failed();
                });
            // Calling the service with a policy name would throw for an unregistered policy in real life.
            authorizationService
                .Setup(x => x.AuthorizeAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<object>(), It.IsAny<string>()))
                .ThrowsAsync(new InvalidOperationException("Authorize by policy name must not be used."));

            return new AnyPolicyAuthorizationFilter(authorizationService.Object, policyProvider.Object);
        }

        private static AuthorizationPolicy CreatePolicy(string permission)
        {
            return new AuthorizationPolicyBuilder().RequireClaim("permission", permission).Build();
        }

        private static AuthorizationFilterContext CreateContext(string actionName)
        {
            var actionDescriptor = new ControllerActionDescriptor
            {
                MethodInfo = typeof(TestActions).GetMethod(actionName),
            };
            var actionContext = new ActionContext(new DefaultHttpContext(), new RouteData(), actionDescriptor);

            return new AuthorizationFilterContext(actionContext, new List<IFilterMetadata>());
        }

        private sealed class TestActions
        {
            [AuthorizeAny(UnregisteredPolicy, RegisteredPolicy)]
            public void UnregisteredThenRegistered() { }

            [AuthorizeAny(OtherRegisteredPolicy, RegisteredPolicy)]
            public void TwoRegistered() { }

            [AuthorizeAny(UnregisteredPolicy)]
            public void OnlyUnregistered() { }

            public void NoAttribute() { }
        }
    }
}
