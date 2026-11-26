using System.ComponentModel.DataAnnotations;

namespace CourseConnect.ViewModels;

public class RegisterViewModel
{
    [Required, StringLength(100, MinimumLength = 2), Display(Name = "Full name")]
    public string FullName { get; set; }

    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; }

    [Required, StringLength(100, MinimumLength = 8), DataType(DataType.Password)]
    public string Password { get; set; }

    [Required, DataType(DataType.Password), Display(Name = "Confirm password")]
    [Compare(nameof(Password), ErrorMessage = "The password and confirmation do not match.")]
    public string ConfirmPassword { get; set; }

    /// <summary>Only "Student" or "Instructor" are accepted (validated server-side).</summary>
    [Required(ErrorMessage = "Please choose how you want to use CourseConnect.")]
    [Display(Name = "I want to join as")]
    public string Role { get; set; } = "Student";
}

public class LoginViewModel
{
    [Required, EmailAddress]
    public string Email { get; set; }

    [Required, DataType(DataType.Password)]
    public string Password { get; set; }

    [Display(Name = "Remember me")]
    public bool RememberMe { get; set; }

    public string ReturnUrl { get; set; }
}

public class ProfileViewModel
{
    [Required, StringLength(100, MinimumLength = 2), Display(Name = "Full name")]
    public string FullName { get; set; }

    public string Email { get; set; }
    public string Role { get; set; }

    [Phone, Display(Name = "Phone number")]
    public string PhoneNumber { get; set; }

    public string ProfileImagePath { get; set; }

    [Display(Name = "Profile picture")]
    public IFormFile ProfileImage { get; set; }
}

public class ChangePasswordViewModel
{
    [Required, DataType(DataType.Password), Display(Name = "Current password")]
    public string CurrentPassword { get; set; }

    [Required, StringLength(100, MinimumLength = 8), DataType(DataType.Password), Display(Name = "New password")]
    public string NewPassword { get; set; }

    [Required, DataType(DataType.Password), Display(Name = "Confirm new password")]
    [Compare(nameof(NewPassword), ErrorMessage = "The new password and confirmation do not match.")]
    public string ConfirmPassword { get; set; }
}
