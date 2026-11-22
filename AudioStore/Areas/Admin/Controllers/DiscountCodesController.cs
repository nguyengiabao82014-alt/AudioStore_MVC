using System;
using System.Linq;
using System.Web.Mvc;
using AudioStore.Models;

namespace AudioStore.Areas.Admin.Controllers
{
    public class DiscountCodesController : Controller
    {
        private DB_AudioStoreEntities db = new DB_AudioStoreEntities();

        private bool CheckAdmin()
        {
            if (Session["User"] is Users u && u.RoleID == 1) return true;
            return false;
        }

        public ActionResult Index()
        {
            if (!CheckAdmin()) return RedirectToAction("Login", "Account", new { area = "" });
            // Sắp xếp theo Code thay vì DiscountID
            var list = db.DiscountCodes.Where(d => d.IsActive == true).OrderByDescending(d => d.Code).ToList();
            return View(list);
        }

        [HttpGet]
        public ActionResult Create()
        {
            if (!CheckAdmin()) return RedirectToAction("Login", "Account", new { area = "" });
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Create(DiscountCodes model)
        {
            if (!CheckAdmin()) return RedirectToAction("Login", "Account", new { area = "" });

            if (ModelState.IsValid)
            {
                var existing = db.DiscountCodes.FirstOrDefault(d => d.Code == model.Code);
                if (existing != null)
                {
                    ModelState.AddModelError("Code", "Mã giảm giá này đã tồn tại trong hệ thống!");
                    return View(model);
                }

                model.IsActive = true;
                db.DiscountCodes.Add(model);
                db.SaveChanges();
                return RedirectToAction("Index");
            }
            return View(model);
        }

        // Đổi int id thành string id vì khóa chính Code là kiểu chuỗi
        public ActionResult Delete(string id)
        {
            if (!CheckAdmin()) return RedirectToAction("Login", "Account", new { area = "" });
            var item = db.DiscountCodes.Find(id);
            if (item != null)
            {
                if (db.Orders.Any(o => o.DiscountCode == id))
                {
                    item.IsActive = false;
                    TempData["SuccessMessage"] = "Mã giảm giá đã được sử dụng trong đơn hàng nên đã được vô hiệu hóa và ẩn khỏi danh sách.";
                }
                else
                {
                    db.DiscountCodes.Remove(item);
                    TempData["SuccessMessage"] = "Đã xóa mã giảm giá thành công.";
                }
                db.SaveChanges();
            }
            return RedirectToAction("Index");
        }
    }
}