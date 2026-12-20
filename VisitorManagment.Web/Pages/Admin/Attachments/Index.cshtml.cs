using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using VisitorManagment.Core.Constants;
using VisitorManagment.DataLayer.Context;

namespace VisitorManagment.Web.Pages.Admin.Attachments
{
    [Authorize]
    public class IndexModel : PageModel
    {
        private readonly VisitorManagmentContext _context;
        private readonly IWebHostEnvironment _environment;
        private static readonly PersianCalendar PersianCalendar = new PersianCalendar();
        private const int PageSize = 30;

        public IndexModel(VisitorManagmentContext context, IWebHostEnvironment environment)
        {
            _context = context;
            _environment = environment;
        }

        [BindProperty(SupportsGet = true)] public string Search { get; set; }
        [BindProperty(SupportsGet = true)] public string Kind { get; set; }
        [BindProperty(SupportsGet = true)] public string FromDate { get; set; }
        [BindProperty(SupportsGet = true)] public string ToDate { get; set; }
        [BindProperty(SupportsGet = true)] public int PageNumber { get; set; } = 1;
        public List<AttachmentRow> Items { get; private set; } = new List<AttachmentRow>();
        public int TotalCount { get; private set; }
        public int PageCount { get; private set; }
        public string ErrorMessage { get; private set; }

        public async Task<IActionResult> OnGetAsync()
        {
            if (!IsSystemAdministrator()) return Forbid();
            Search = NormalizeDigits((Search ?? string.Empty).Trim()).Replace('\u200c', ' ');
            Kind = (Kind ?? string.Empty).Trim().ToLowerInvariant();
            var selectedKindCode = 0;
            switch (Kind)
            {
                case "document": selectedKindCode = 1; break;
                case "payslip": selectedKindCode = 2; break;
                case "dastor": selectedKindCode = 3; break;
                case "instruction": selectedKindCode = 4; break;
                default: Kind = string.Empty; break;
            }

            DateTime? from = null, toExclusive = null;
            if (!string.IsNullOrWhiteSpace(FromDate))
            {
                if (!TryParsePersianDate(FromDate, out var value)) ErrorMessage = "تاریخ شروع را شمسی وارد کنید؛ نمونه: ۱۴۰۵/۰۱/۰۱.";
                else from = value.Date;
            }
            if (!string.IsNullOrWhiteSpace(ToDate))
            {
                if (!TryParsePersianDate(ToDate, out var value)) ErrorMessage = "تاریخ پایان را شمسی وارد کنید؛ نمونه: ۱۴۰۵/۰۱/۳۰.";
                else toExclusive = value.Date.AddDays(1);
            }
            if (from.HasValue && toExclusive.HasValue && from.Value >= toExclusive.Value)
                ErrorMessage = "تاریخ شروع نمی‌تواند بعد از تاریخ پایان باشد.";
            if (!string.IsNullOrWhiteSpace(ErrorMessage)) return Page();

            IQueryable<AttachmentRow> query =
                _context.Files.AsNoTracking().Where(f => f.Attachment != null && f.Attachment != "")
                    .Select(f => new AttachmentRow { FileId = f.Id, AttachmentId = (int?)null, KindCode = 1, StoredName = Convert.ToString((object)f.Attachment),
                        RegDate = f.RegDate, PersonalCode = f.PersonalCode, FirstName = f.FirstName,
                        LastName = f.LastName, RankTitle = f.RankTitle, UnitTitle = f.UnitTitle })
                .Concat(_context.Files.AsNoTracking().Where(f => f.FishAttachment != null && f.FishAttachment != "")
                    .Select(f => new AttachmentRow { FileId = f.Id, AttachmentId = (int?)null, KindCode = 2, StoredName = Convert.ToString((object)f.FishAttachment),
                        RegDate = f.RegDate, PersonalCode = f.PersonalCode, FirstName = f.FirstName,
                        LastName = f.LastName, RankTitle = f.RankTitle, UnitTitle = f.UnitTitle }))
                .Concat(_context.Files.AsNoTracking().Where(f => f.AttachDastor != null && f.AttachDastor != "")
                    .Select(f => new AttachmentRow { FileId = f.Id, AttachmentId = (int?)null, KindCode = 3, StoredName = Convert.ToString((object)f.AttachDastor),
                        RegDate = f.RegDate, PersonalCode = f.PersonalCode, FirstName = f.FirstName,
                        LastName = f.LastName, RankTitle = f.RankTitle, UnitTitle = f.UnitTitle }))
                .Concat(_context.FileAttachments.AsNoTracking()
                    .Where(a => a.FileUplodeAttacmentDastor != null && a.FileUplodeAttacmentDastor != "")
                    .Select(a => new AttachmentRow { FileId = a.FileId, AttachmentId = a.Id, KindCode = 4,
                        StoredName = Convert.ToString((object)a.FileUplodeAttacmentDastor), RegDate = a.File.RegDate,
                        PersonalCode = a.File.PersonalCode, FirstName = a.File.FirstName,
                        LastName = a.File.LastName, RankTitle = a.File.RankTitle, UnitTitle = a.File.UnitTitle }));

            if (selectedKindCode > 0) query = query.Where(x => x.KindCode == selectedKindCode);
            if (from.HasValue) query = query.Where(x => x.RegDate >= from.Value);
            if (toExclusive.HasValue) query = query.Where(x => x.RegDate < toExclusive.Value);
            if (!string.IsNullOrEmpty(Search))
            {
                var searchTerms = Search.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                    .Where(term => term.Length > 0).Take(6).ToArray();
                if (searchTerms.Length == 1 && int.TryParse(searchTerms[0], out var numericSearch))
                {
                    query = query.Where(x => x.FileId == numericSearch || (x.PersonalCode ?? "").Contains(searchTerms[0]));
                }
                else
                {
                    // هر واژهٔ نام می‌تواند در نام، نام خانوادگی، کد پرسنلی یا یگان باشد؛
                    // در نتیجه جست‌وجوی نام خانوادگی و نام کامل چندبخشی هر دو نتیجه می‌دهند.
                    foreach (var term in searchTerms)
                    {
                        var currentTerm = term;
                        query = query.Where(x => (x.PersonalCode ?? "").Contains(currentTerm) ||
                            (x.FirstName ?? "").Contains(currentTerm) ||
                            (x.LastName ?? "").Contains(currentTerm) ||
                            (x.UnitTitle ?? "").Contains(currentTerm));
                    }
                }
            }

            TotalCount = await query.CountAsync();
            PageCount = Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
            PageNumber = Math.Max(1, Math.Min(PageNumber, PageCount));
            Items = await query.OrderByDescending(x => x.RegDate).ThenByDescending(x => x.FileId)
                .Skip((PageNumber - 1) * PageSize).Take(PageSize).ToListAsync();
            return Page();
        }

        public async Task<IActionResult> OnGetPreviewAsync(int fileId, string kind, int? attachmentId)
        {
            if (!IsSystemAdministrator()) return Forbid();
            var file = await ResolveFileAsync(fileId, kind, attachmentId);
            if (file == null) return NotFound();
            var ext = Path.GetExtension(file).ToLowerInvariant();
            if (!IsSafeExtension(ext) || (ext != ".pdf" && !IsImage(ext))) return BadRequest();
            return StreamFile(file, ext, false);
        }

        public async Task<IActionResult> OnGetDownloadAsync(int fileId, string kind, int? attachmentId)
        {
            if (!IsSystemAdministrator()) return Forbid();
            var file = await ResolveFileAsync(fileId, kind, attachmentId);
            if (file == null) return NotFound();
            var ext = Path.GetExtension(file).ToLowerInvariant();
            if (!IsSafeExtension(ext)) return BadRequest();
            return StreamFile(file, ext, true);
        }

        private async Task<string> ResolveFileAsync(int fileId, string kind, int? attachmentId)
        {
            if (fileId <= 0) return null;
            string name, folder;
            switch ((kind ?? "").Trim().ToLowerInvariant())
            {
                case "document":
                    name = await _context.Files.Where(f => f.Id == fileId).Select(f => f.Attachment).SingleOrDefaultAsync();
                    folder = "FileAttachment"; break;
                case "payslip":
                    name = await _context.Files.Where(f => f.Id == fileId).Select(f => f.FishAttachment).SingleOrDefaultAsync();
                    folder = "FishAttachment"; break;
                case "dastor":
                    name = await _context.Files.Where(f => f.Id == fileId).Select(f => f.AttachDastor).SingleOrDefaultAsync();
                    folder = "AttachDastor"; break;
                case "instruction":
                    if (!attachmentId.HasValue || attachmentId.Value <= 0) return null;
                    name = await _context.FileAttachments.Where(a => a.Id == attachmentId.Value && a.FileId == fileId)
                        .Select(a => a.FileUplodeAttacmentDastor).SingleOrDefaultAsync();
                    folder = "AttachDastor"; break;
                default: return null;
            }
            if (string.IsNullOrWhiteSpace(name) || Path.GetFileName(name) != name) return null;
            var root = string.IsNullOrWhiteSpace(_environment.WebRootPath)
                ? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot") : _environment.WebRootPath;
            var directory = Path.GetFullPath(Path.Combine(root, folder));
            var path = Path.GetFullPath(Path.Combine(directory, name));
            var prefix = directory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || !System.IO.File.Exists(path)) return null;
            return path;
        }

        private IActionResult StreamFile(string path, string extension, bool download)
        {
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            Response.Headers["Cache-Control"] = "private, no-store";
            var result = new FileStreamResult(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read), GetContentType(extension))
                { EnableRangeProcessing = true };
            if (download) result.FileDownloadName = "attachment" + extension;
            else Response.Headers["Content-Disposition"] = "inline; filename=\"attachment" + extension + "\"";
            return result;
        }

        public bool CanPreview(AttachmentRow row)
        {
            var ext = row.Extension.ToLowerInvariant();
            return ext == ".pdf" || IsImage(ext);
        }

        public string KindTitle(string kind)
        {
            switch (kind)
            {
                case "payslip": return "فیش حقوقی";
                case "dastor": return "اسکن دستور";
                case "instruction": return "پیوست تکمیلی";
                default: return "مدرک درخواست";
            }
        }

        public string PersianDate(DateTime date) =>
            PersianCalendar.GetYear(date).ToString("0000") + "/" +
            PersianCalendar.GetMonth(date).ToString("00") + "/" +
            PersianCalendar.GetDayOfMonth(date).ToString("00");

        private bool IsSystemAdministrator() =>
            User.FindFirst("RoleTypeId")?.Value == SystemRoleTypes.SystemAdministrator.ToString();

        private static bool IsImage(string ext) =>
            ext == ".jpg" || ext == ".jpeg" || ext == ".png" || ext == ".gif" || ext == ".bmp";
        private static bool IsSafeExtension(string ext) =>
            IsImage(ext) || ext == ".pdf" || ext == ".doc" || ext == ".docx" ||
            ext == ".rar" || ext == ".zip" || ext == ".xls" || ext == ".xlsx";

        private static string GetContentType(string ext)
        {
            switch (ext)
            {
                case ".jpg": case ".jpeg": return "image/jpeg";
                case ".png": return "image/png";
                case ".gif": return "image/gif";
                case ".bmp": return "image/bmp";
                case ".pdf": return "application/pdf";
                case ".doc": return "application/msword";
                case ".docx": return "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
                case ".xls": return "application/vnd.ms-excel";
                case ".xlsx": return "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
                case ".rar": return "application/vnd.rar";
                case ".zip": return "application/zip";
                default: return "application/octet-stream";
            }
        }

        private static bool TryParsePersianDate(string value, out DateTime result)
        {
            result = default(DateTime);
            var p = NormalizeDigits(value ?? "").Replace('-', '/').Split('/');
            if (p.Length != 3 || !int.TryParse(p[0], out var y) || !int.TryParse(p[1], out var m) || !int.TryParse(p[2], out var d)) return false;
            try { result = PersianCalendar.ToDateTime(y, m, d, 0, 0, 0, 0); return true; }
            catch (ArgumentOutOfRangeException) { return false; }
        }

        private static string NormalizeDigits(string value)
        {
            var chars = value.Trim().ToCharArray();
            for (var i = 0; i < chars.Length; i++)
            {
                if (chars[i] >= '\u06F0' && chars[i] <= '\u06F9') chars[i] = (char)('0' + chars[i] - '\u06F0');
                else if (chars[i] >= '\u0660' && chars[i] <= '\u0669') chars[i] = (char)('0' + chars[i] - '\u0660');
            }
            return new string(chars);
        }
    }

    public sealed class AttachmentRow
    {
        public int FileId { get; set; }
        public int? AttachmentId { get; set; }
        public int KindCode { get; set; }
        public string Kind
        {
            get
            {
                switch (KindCode)
                {
                    case 2: return "payslip";
                    case 3: return "dastor";
                    case 4: return "instruction";
                    default: return "document";
                }
            }
        }
        public string StoredName { get; set; }
        public DateTime RegDate { get; set; }
        public string PersonalCode { get; set; }
        public string FirstName { get; set; }
        public string LastName { get; set; }
        public string RankTitle { get; set; }
        public string UnitTitle { get; set; }
        public string FullName => ((FirstName ?? "") + " " + (LastName ?? "")).Trim();
        public string Extension => Path.GetExtension(StoredName ?? "");
    }
}