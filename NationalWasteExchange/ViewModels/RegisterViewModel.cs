using System.ComponentModel.DataAnnotations;

namespace NationalWasteExchange.ViewModels
{
    public class RegisterViewModel
    {
        [Required(ErrorMessage = "Email address is required.")]
        [EmailAddress(ErrorMessage = "That does not look like a valid email. Use the format name@company.com.")]
        public string Email { get; set; }

        [Required(ErrorMessage = "Password is required.")]
        [StringLength(100, MinimumLength = 6, ErrorMessage = "Password must be at least 6 characters long.")]
        [RegularExpression(@"^(?=.*[A-Za-z])(?=.*\d).+$", ErrorMessage = "Password must be at least 6 characters and include at least one letter and one number.")]
        [DataType(DataType.Password)]
        public string Password { get; set; }

        [Required(ErrorMessage = "Confirm Password is required.")]
        [DataType(DataType.Password)]
        [Compare("Password", ErrorMessage = "The two passwords do not match. Type the same password in both boxes.")]
        [Display(Name = "Confirm Password")]
        public string ConfirmPassword { get; set; }

        [Required(ErrorMessage = "Phone number is required.")]
        [Display(Name = "Phone Number")]
        [RegularExpression(@"^[0-9+\-\s]{7,15}$", ErrorMessage = "Phone number must be 7 to 15 digits, e.g. 098765432112.")]
        public string PhoneNumber { get; set; }

        [Required(ErrorMessage = "Full name is required.")]
        [Display(Name = "Full Name")]
        public string FullName { get; set; }

        [Required(ErrorMessage = "Please choose an account role from the list.")]
        public string Role { get; set; } // "Producer", "Recycler" or "Home"

        // Business Profile Details (only required for company roles: Producer / Recycler)
        [Display(Name = "Business Name")]
        public string BusinessName { get; set; }

        [Display(Name = "Registration Number")]
        public string RegistrationNumber { get; set; }

        public string Address { get; set; }

        public string City { get; set; }

        public string Region { get; set; }

        public double Latitude { get; set; }

        public double Longitude { get; set; }
    }
}