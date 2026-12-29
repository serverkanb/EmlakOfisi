using EmlakOfisi.BusinessLayer.Abstract;
using EmlakOfisi.BusinessLayer.Helpers;
using EmlakOfisi.EntityLayer.Constants;
using EmlakOfisi.EntityLayer.Entities;
using EmlakOfisi.EntityLayer.Enums;
using EmlakOfisi.WebUI.Extensions;
using EmlakOfisi.WebUI.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EmlakOfisi.WebUI.Controllers.Api
{
    // Mobil uygulama: müşteri listesi (salt okunur). Görünürlük web ile aynı serviste/sorguda uygulanır.
    // Sadece token kabul edilir, web çerezi kabul edilmez; bu yüzden antiforgery gerekmez.
    [ApiController]
    [Route("api/contacts")]
    [Authorize(AuthenticationSchemes = AuthApiController.BearerScheme, Roles = RoleNames.Staff)]
    [IgnoreAntiforgeryToken]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public class ContactApiController : ControllerBase
    {
        public const int PageSize = 20;

        private readonly IContactService _contactService;

        public ContactApiController(IContactService contactService)
        {
            _contactService = contactService;
        }

        // Son sayfadan sonrası istenirse Items boş döner (TotalCount doludur)
        [HttpGet]
        public ActionResult<ApiPagedResult<ApiContactItem>> List(string? q, ContactRole? role, int page = 1)
        {
            var userId = User.GetUserId();
            page = Math.Max(page, 1);
            var (items, total) = _contactService.TGetVisibleList(userId, User.CanSeeAll(), q, role, page, PageSize);

            return new ApiPagedResult<ApiContactItem>
            {
                Items = items.Select(c => ToItem(c, userId)).ToList(),
                Page = page,
                PageSize = PageSize,
                TotalCount = total
            };
        }

        private static ApiContactItem ToItem(Contact c, int userId)
        {
            var valid = c.PhoneNormalized.Length == 10 && c.PhoneNormalized.All(char.IsAsciiDigit);
            return new ApiContactItem
            {
                ContactId = c.ContactId,
                FullName = $"{c.Name} {c.Surname}",
                Phone = c.Phone,
                DialNumber = valid ? PhoneNormalizer.ToWhatsApp(c.PhoneNormalized) : null,
                IsBuyer = c.IsBuyer,
                IsSeller = c.IsSeller,
                IsTenant = c.IsTenant,
                IsLandlord = c.IsLandlord,
                Visibility = c.Visibility,
                IsMine = c.CreatedByUserId == userId
            };
        }
    }
}
