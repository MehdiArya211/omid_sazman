using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using VisitorManagment.Core.DTOs;
using VisitorManagment.Core.Services.Interfaces;
using VisitorManagment.DataLayer.Context;
using VisitorManagment.DataLayer.Entities.User;
using VisitorManagment.DataLayer.Entities.VisitorManagment;

namespace VisitorManagment.Core.Services
{
    public class WorkFlowService : IWorkFlowService
    {

        private readonly VisitorManagmentContext _context;
        public WorkFlowService(VisitorManagmentContext context)
        {
            _context = context;

        }

        /// <summary>
        /// اطلاعات موردنیاز را دریافت می‌کند.
        /// </summary>
        public List<Role> GetrcvrList(int roleId)
        {
            var rcvrList = _context.WorkFlows.Where(c => c.SndrRoleId == roleId).Select(c => c.RcvrRoleId).ToList();
            return _context.UserRoles.Include(u => u.Role).Where(u => rcvrList.Contains(u.RoleId))
                .Select(u => new Role()
                {
                    Title = u.Role.Title,
                }).ToList();
        }

        /// <summary>
        /// اطلاعات موردنیاز را دریافت می‌کند.
        /// </summary>
        public List<Users> GetRecieverUserListByFileId(int fileId, int userId)
        {
            if (fileId <= 0 || userId <= 0) return new List<Users>();

            // فرستندگان ثبت‌شده در تاریخچه کارتابل، مقصدهای معتبر عودت هستند.
            // برای داده‌های قدیمی که کارتابل آن‌ها حذف شده، ثبت‌کنندگان هامش نیز به‌عنوان مسیر جایگزین لحاظ می‌شوند.
            var senderIds = _context.Cartables.AsNoTracking()
                .Where(item => item.FileId == fileId)
                .Select(item => item.SndrUserId)
                .Union(_context.Hameshes.AsNoTracking()
                    .Where(item => item.FileId == fileId && item.UserDesc != null && item.UserDesc.Trim() != "")
                    .Select(item => item.UserId))
                .Where(id => id != userId)
                .Distinct();

            return _context.Users.AsNoTracking()
                .Where(user => senderIds.Contains(user.Id) && user.IsActive && !user.IsDelete)
                .OrderBy(user => user.FirstName).ThenBy(user => user.LastName)
                .ToList();
        }

        /// <summary>
        /// اطلاعات موردنیاز را دریافت می‌کند.
        /// </summary>
        public Users GetRecieverUserByFileId(int fileId)
        {

            var latestSenderId = _context.Cartables.AsNoTracking()
                .Where(item => item.FileId == fileId)
                .OrderByDescending(item => item.RegDate).ThenByDescending(item => item.Id)
                .Select(item => item.SndrUserId).FirstOrDefault();

            return _context.Users.AsNoTracking().FirstOrDefault(user => user.Id == latestSenderId);
        }

        /// <summary>
        /// اطلاعات موردنیاز را دریافت می‌کند.
        /// </summary>
        public List<Users> GetRecieverUserListBySndrRoleId(int roleId, int unitDutyCode, int unitCode, int codeGha, int fileId, int roleTypeId)
        {
            if (roleId <= 0 || fileId <= 0)
                return new List<Users>();

            // دسترسی نقش و کاربران گیرنده در یک پرس‌وجوی واحد خوانده می‌شوند تا تغییر هم‌زمان
            // گردش‌کار یا عضویت نقش‌ها نتیجه‌ای نیمه‌کاره و خالی تولید نکند.
            var receiverRoleIds = _context.WorkFlows.AsNoTracking()
                .Where(workFlow => workFlow.SndrRoleId == roleId)
                .Select(workFlow => workFlow.RcvrRoleId);

            var candidates = _context.UserRoles.AsNoTracking()
                .Where(userRole =>
                    receiverRoleIds.Contains(userRole.RoleId) &&
                    !userRole.Role.IsDelete &&
                    userRole.User.IsActive &&
                    !userRole.User.IsDelete)
                .OrderBy(userRole => userRole.Role.SortNumMoavenat)
                .ThenBy(userRole => userRole.User.FirstName)
                .ThenBy(userRole => userRole.User.LastName)
                .Select(userRole => new Users
                {
                    ActiveCode = userRole.User.ActiveCode,
                    LastName = userRole.User.LastName,
                    FirstName = userRole.User.FirstName,
                    RankTitle = userRole.User.RankTitle,
                    BranchTitle = userRole.User.BranchTitle,
                    UserName = userRole.User.UserName,
                    UnitDutyTitle = userRole.User.UnitDutyTitle,
                    JobDes = userRole.Role.Title,
                    Id = userRole.UserId
                })
                .ToList();

            // اگر کاربری از چند نقشِ مقصد مجاز باشد، در فهرست فقط یک‌بار نمایش داده شود.
            return candidates
                .GroupBy(user => user.Id)
                .Select(group => group.First())
                .ToList();
        }



        /// <summary>
        /// اطلاعات موردنیاز را دریافت می‌کند.
        /// </summary>
        public List<Users> GetRecieverFarmandehiNezajaList(int roleId)
        {

            var rcvrList = _context.WorkFlows.Where(w => w.SndrRoleId == roleId).Select(c => c.RcvrRoleId).ToList();

            var res = _context.UserRoles.Include(u => u.User).Where(u => rcvrList.Contains(u.RoleId))
              .Select(u => new Users()
              {
                  ActiveCode = u.User.ActiveCode,
                  LastName = u.User.LastName,
                  FirstName = u.User.FirstName,
                  RankTitle = u.User.RankTitle,
                  BranchTitle = u.User.BranchTitle,
                  UserName = u.User.UserName,
                  UnitDutyTitle = u.User.UnitDutyTitle,
                  JobDes = u.User.JobDes,
                  Id = u.UserId
              }).OrderBy(u => u.RankTitle).ToList();

            return res;
        }

        /// <summary>
        /// اطلاعات موردنیاز را دریافت می‌کند.
        /// </summary>
        public ListUserForAoudatToCartable GetRecieverUserListByFileIdDto(int fileId)
        {
            var users = _context.Hameshes.Include(h => h.User)
                .Where(h => h.FileId == fileId).Select(h => h.User).OrderBy(h => h.Id).Distinct().ToList();

            var list = new ListUserForAoudatToCartable();

            list.Users = users.Select(x => new UserForSendToCartable
            {
                Id = x.Id,
                PersonalCode = x.UserName,
                FirstName = x.FirstName,
                LastName = x.LastName,
                UserName = x.UserName,
                BranchTitle = x.BranchTitle,
                JobDes = x.JobDes,
                RankTitle = x.RankTitle,
                UnitDutyCode = x.UnitDutyCode,
                UnitDutyTitle = x.UnitDutyTitle,
                UnitTitle = x.UnitTitle,
                CodGhaTitle = x.CodGhaTitle,
                CodGha = x.CodGha,
            }).ToList();


            return list;
        }

        /// <summary>
        /// لیست کاربرانی که یک نقش به آنها دسترسی دارد
        /// </summary>
        /// <param name="roleId"></param>
        /// <returns></returns>
        public List<WorkFlowViewModel> GetReciverList(int roleId)
        {
            var rcvrList = _context.WorkFlows
                .Include(x => x.Role)
                .ThenInclude(x => x.UserRoles)
                .ThenInclude(x => x.User)
                .Where(c => c.SndrRoleId == roleId)
                .ToList();

            var workFlow = new List<WorkFlowViewModel>();

            workFlow = rcvrList.Select(x => new WorkFlowViewModel
            {
                Id = x.Role.RoleId,
                Title = x.Role.Title,
                RankTitle = x.Role.UserRoles.Select(x => x.User.RankTitle).FirstOrDefault(),
                Fname = x.Role.UserRoles.Select(x => x.User.FirstName).FirstOrDefault(),
                Lname = x.Role.UserRoles.Select(x => x.User.LastName).FirstOrDefault(),
                SenderRoleId = x.SndrRoleId,
                ReciverRoleId = x.RcvrRoleId,
                PersonalCode = x.Role.UserRoles.Select(x => x.User.UserName).FirstOrDefault(),

            }).ToList();


            return workFlow;
        }

        /// <summary>
        /// لیست کاربرانی که یک نقش به آنها دسترسی ندارد
        /// </summary>
        /// <param name="roleId"></param>
        /// <returns></returns>
        public List<WorkFlowViewModel> GetUnAccessList(int roleId)
        {
            var reciverList = _context.WorkFlows.Where(x => x.SndrRoleId == roleId).Select(x => x.RcvrRoleId).ToList();

            var rcvrList = _context.Roles
                .Include(x => x.UserRoles)
                .ThenInclude(x => x.User)
                .Where(c => (!reciverList.Contains(c.RoleId)))
                .ToList();

            var workFlow = new List<WorkFlowViewModel>();

            workFlow = rcvrList.Select(x => new WorkFlowViewModel
            {
                Id = x.RoleId,
                Title = x.Title,
                RankTitle = x.UserRoles.Select(x => x.User.RankTitle).FirstOrDefault(),
                Fname = x.UserRoles.Select(x => x.User.FirstName).FirstOrDefault(),
                Lname = x.UserRoles.Select(x => x.User.LastName).FirstOrDefault(),
                SenderRoleId = 0,
                ReciverRoleId = 0,
                PersonalCode = x.UserRoles.Select(x => x.User.UserName).FirstOrDefault(),

            }).ToList();


            return workFlow;
        }

        /// <summary>
        /// اعطای دسترسی هر نقش به چه نقش هایی دسترسی دارد
        /// </summary>
        /// <param name="reciverRoleList"></param>
        /// <param name="roleId"></param>
        /// <param name="addUserId"></param>
        public void AddAccessToRole(List<int> reciverRoleList, int roleId, int addUserId)
        {
            if (roleId <= 0 || reciverRoleList == null || reciverRoleList.Count == 0)
            {
                return;
            }

            var requestedRoleIds = reciverRoleList.Where(id => id > 0 && id != roleId).Distinct().ToList();
            var existingRoleIds = _context.WorkFlows
                .Where(item => item.SndrRoleId == roleId && requestedRoleIds.Contains(item.RcvrRoleId))
                .Select(item => item.RcvrRoleId)
                .ToList();

            var workFlows = requestedRoleIds
                .Where(id => !existingRoleIds.Contains(id))
                .Select(id => new WorkFlow
                {
                    RcvrRoleId = id,
                    SndrRoleId = roleId,
                    RegUserId = addUserId,
                    RegDate = DateTime.Now
                })
                .ToList();

            if (workFlows.Count == 0)
            {
                return;
            }

            _context.WorkFlows.AddRange(workFlows);
            _context.SaveChanges();
        }

        /// <summary>
        /// اطلاعات مشخص‌شده را حذف می‌کند.
        /// </summary>
        public void RemoveAccessToRole(List<int> reciverRoleList, int roleId, int addUserId)
        {
            if (roleId <= 0 || reciverRoleList == null || reciverRoleList.Count == 0)
            {
                return;
            }

            var requestedRoleIds = reciverRoleList.Where(id => id > 0).Distinct().ToList();
            var workFlows = _context.WorkFlows
                .Where(item => item.SndrRoleId == roleId && requestedRoleIds.Contains(item.RcvrRoleId))
                .ToList();

            if (workFlows.Count == 0)
            {
                return;
            }

            _context.WorkFlows.RemoveRange(workFlows);
            _context.SaveChanges();
        }
    }
}
