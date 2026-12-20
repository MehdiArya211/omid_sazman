using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using VisitorManagment.DataLayer.Context;

namespace VisitorManagment.DataLayer.Migrations
{
    /// <summary>منوی مدیریت پیوست‌ها را فقط برای مدیر سامانه فعال می‌کند.</summary>
    [DbContext(typeof(VisitorManagmentContext))]
    [Migration("20261220100000_AddAttachmentManagementMenu")]
    public partial class AddAttachmentManagementMenu : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
DECLARE @PermissionId INT;
DECLARE @ParentPermissionId INT;

SELECT TOP (1) @ParentPermissionId = ParentID
FROM Permission
WHERE MenuUrl IN ('/Admin/Users', '/Admin/Users/Index')
   OR SubUrl IN ('/Admin/Users', '/Admin/Users/Index')
ORDER BY PermissionId;

SELECT @PermissionId = PermissionId
FROM Permission
WHERE MenuUrl = '/Admin/Attachments/Index'
   OR SubUrl = '/Admin/Attachments/Index';

IF @PermissionId IS NULL
BEGIN
    INSERT INTO Permission
        (PermissionTitle, ParentID, ParentUrl, SubUrl, [Order], ShowAll, IsActive, IconName, MenuUrl)
    VALUES
        (N'مدیریت پیوست‌ها', @ParentPermissionId, NULL, '/Admin/Attachments/Index',
         COALESCE((SELECT MAX([Order]) + 1 FROM Permission WHERE ParentID = @ParentPermissionId), 9999),
         0, 1, 'ti-paperclip', '/Admin/Attachments/Index');
    SET @PermissionId = SCOPE_IDENTITY();
END;

INSERT INTO RolePermission (RoleId, PermissionId)
SELECT role.RoleId, @PermissionId
FROM Roles role
WHERE role.RoleType = 100
  AND role.IsDelete = 0
  AND NOT EXISTS
  (
      SELECT 1 FROM RolePermission access
      WHERE access.RoleId = role.RoleId AND access.PermissionId = @PermissionId
  );
");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
DELETE access
FROM RolePermission access
INNER JOIN Permission menu ON menu.PermissionId = access.PermissionId
WHERE menu.MenuUrl = '/Admin/Attachments/Index'
   OR menu.SubUrl = '/Admin/Attachments/Index';

DELETE FROM Permission
WHERE MenuUrl = '/Admin/Attachments/Index'
   OR SubUrl = '/Admin/Attachments/Index';
");
        }
    }
}