using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Zentra.Web.Models;
using Zentra.Web.Services;
using Zentra.Web.ViewModels;

namespace Zentra.Web.Controllers;

public class AccountController(AccountService accounts) : PortalController
{
    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        ViewBag.ContinueSignIn = !string.IsNullOrEmpty(returnUrl);

        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Home");
        }

        return View(new LoginForm());
    }

    [AllowAnonymous]
    [HttpPost]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Login(LoginForm form)
    {
        if (ModelState.IsValid && Roles.All.Contains(form.Role))
        {
            User? user;
            try
            {
                user = await accounts.Login(form);
            }
            catch (Exception ex) when (ex is Microsoft.EntityFrameworkCore.DbUpdateException or System.Data.Common.DbException)
            {
                AddFailure(ex);
                form.Password = "";
                ModelState.Remove(nameof(form.Password));
                return View(form);
            }

            if (user != null)
            {
                await SignIn(user);

                if (user.MustChangePassword)
                {
                    return RedirectToAction(nameof(ChangePassword));
                }

                return RedirectToAction("Index", "Home");
            }
        }

        ModelState.AddModelError(
            "",
            "Unable to sign in. Verify your assigned ID, role and password, or contact your administrator."
        );

        form.Password = "";
        ModelState.Remove(nameof(form.Password));

        return View(form);
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync();

        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    public IActionResult ChangePassword()
    {
        return View(new PasswordForm());
    }

    [HttpPost]
    public async Task<IActionResult> ChangePassword(PasswordForm form)
    {
        if (ModelState.IsValid)
        {
            try
            {
                var user = await accounts.ChangePassword(form);

                await SignIn(user);

                TempData["Success"] = "Password changed successfully.";

                return RedirectToAction("Index", "Home");
            }
            catch (RuleException e)
            {
                ModelState.AddModelError("", e.Message);
            }
            catch (AccessException)
            {
                return Forbid();
            }
            catch (Exception ex) when (ex is Microsoft.EntityFrameworkCore.DbUpdateException or System.Data.Common.DbException)
            {
                AddFailure(ex);
            }
        }

        return View(new PasswordForm());
    }

    [AllowAnonymous]
    public IActionResult Denied()
    {
        Response.StatusCode = 403;

        return View();
    }

    [AllowAnonymous]
    public IActionResult Help()
    {
        return RedirectToAction("Contact", "Home");
    }

    private Task SignIn(User user)
    {
        var claims = new[]
        {
            new Claim(
                ClaimTypes.NameIdentifier,
                user.UserId.ToString()
            ),

            new Claim(
                ClaimTypes.Name,
                user.DisplayName
            ),

            new Claim(
                ClaimTypes.Role,
                user.Role
            ),

            new Claim("personnel", user.PersonnelId),

            new Claim("stamp", user.SecurityStamp),

            new Claim(
                "must_change",
                user.MustChangePassword ? "true" : "false"
            )
        };

        var identity = new ClaimsIdentity(
            claims,
            CookieAuthenticationDefaults.AuthenticationScheme
        );

        var principal = new ClaimsPrincipal(identity);

        var properties = new AuthenticationProperties
        {
            IsPersistent = false,
            AllowRefresh = true
        };

        return HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            properties
        );
    }
}