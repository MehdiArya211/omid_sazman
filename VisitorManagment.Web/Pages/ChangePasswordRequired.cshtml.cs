using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Logging;
using System;
using VisitorManagment.Core.DTOs;
using VisitorManagment.Core.Services.Interfaces;

namespace VisitorManagment.Web.Pages
{
    /// <summary>
    /// صفحه تغییر اجباری رمز برای حسابی که تکمیل ورود یا بازنشانی مدیر لازم دارد.
    /// </summary>
    [Authorize]
    public class ChangePasswordRequiredModel : PageModel
    {
        #region Fields and constructor

        private readonly IUserService _userService;
        private readonly ILogger<ChangePasswordRequiredModel> _logger;

        public ChangePasswordRequiredModel(IUserService userService, ILogger<ChangePasswordRequiredModel> logger)
        {
            _userService = userService;
            _logger = logger;
        }

        #endregion

        #region Properties

        [BindProperty]
        public RequiredPasswordChangeViewModel Input { get; set; } = new RequiredPasswordChangeViewModel();


        #endregion

        #region Page handlers

        /// <summary>
        /// مطمئن می‌شود فقط کاربری که واقعاً نیازمند تغییر رمز است این صفحه را مشاهده کند.
        /// </summary>
        public IActionResult OnGet()
        {
            var userId = GetCurrentUserId();
            return userId > 0 && _userService.IsLoginPasswordSetupRequired(userId)
                ? Page()
                : RedirectToPage("/Visitor/Index");
        }

        /// <summary>
        /// رمز موقت و پیچیدگی رمز جدید را کنترل می‌کند و پس از موفقیت، نشست قبلی را خاتمه می‌دهد.
        /// </summary>
        public async Task<IActionResult> OnPostAsync()
        {
            if (!ModelState.IsValid) return Page();

            var userId = GetCurrentUserId();
            try
            {
                if (userId <= 0 || !await _userService.ChangeRequiredPasswordAsync(
                    userId, Input.CurrentPassword, Input.NewPassword, HttpContext.RequestAborted))
                {
                    ModelState.AddModelError(string.Empty, "رمز فعلی صحیح نیست یا رمز جدید شرایط لازم را ندارد.");
                    return Page();
                }
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Required password change failed for user {UserId}", userId);
                ModelState.AddModelError(string.Empty, "ثبت رمز با خطای موقت سامانه روبه‌رو شد. لطفاً دوباره تلاش کنید.");
                return Page();
            }

            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            TempData["PasswordChanged"] = "رمز عبور با موفقیت تغییر کرد؛ اکنون با رمز جدید وارد شوید.";
            return RedirectToPage("/Index");
        }

        #endregion

        #region Helpers

        private int GetCurrentUserId()
        {
            return int.TryParse((User.FindFirst("Id")?.Value ?? User.FindFirstValue(ClaimTypes.NameIdentifier)), out var userId) ? userId : 0;
        }

        #endregion
    }
}
