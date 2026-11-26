using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Mvc;
using AudioStore.Models;

namespace AudioStore.Controllers
{
    public class HomeController : Controller
    {
        private DB_AudioStoreEntities db = new DB_AudioStoreEntities();

        private static string SanitizeDisplayKeyword(string rawKeyword)
        {
            if (string.IsNullOrWhiteSpace(rawKeyword))
                return string.Empty;

            string cleaned = new string(rawKeyword.Where(c => !char.IsControl(c)).ToArray()).Trim();
            if (cleaned.Length > 100)
                cleaned = cleaned.Substring(0, 100).Trim();

            return cleaned;
        }

        private static List<string> ExtractSearchTokens(string keyword)
        {
            if (string.IsNullOrWhiteSpace(keyword))
                return new List<string>();

            string normalized = Regex.Replace(keyword, @"[^\p{L}\p{N}\s\-\+\.\(\)]", " ");
            normalized = normalized.Replace("_", " ");

            return normalized
                .Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(t => t.Trim().ToLowerInvariant())
                .Where(t => !string.IsNullOrEmpty(t))
                .Distinct()
                .Take(6)
                .ToList();
        }

        public ActionResult Index(int? categoryId)
        {
            ViewBag.Categories = db.Categories.ToList();
            ViewBag.Brands = db.Brands.ToList();

            var activeDiscounts = db.DiscountCodes
                .Where(d => d.IsActive == true && (!d.ExpiryDate.HasValue || d.ExpiryDate.Value >= DateTime.Now) && (!d.UsageLimit.HasValue || d.UsageLimit.Value > 0))
                .Take(4)
                .ToList();
            ViewBag.DiscountCodes = activeDiscounts;

            var query = db.Products
                .Include(p => p.Brands)
                .Include(p => p.Categories)
                .Where(p => p.IsActive == true);

            if (categoryId.HasValue && categoryId.Value > 0)
            {
                query = query.Where(p => p.CategoryID == categoryId.Value);
                ViewBag.SelectedCategoryId = categoryId.Value;
            }

            var dsSanPham = query.OrderByDescending(p => p.ProductID).ToList();
            return View(dsSanPham);
        }

        [ValidateInput(false)]
        public ActionResult Search(
            string keyword,
            int? categoryId,
            int? brandId,
            bool? isWireless,
            decimal? minPrice,
            decimal? maxPrice,
            string sortBy,
            string sortOrder)
        {
            ViewBag.Categories = db.Categories.ToList();
            ViewBag.Brands = db.Brands.ToList();

            string safeKeyword = SanitizeDisplayKeyword(keyword);
            var tokens = ExtractSearchTokens(safeKeyword);

            int? validCategoryId = (categoryId.HasValue && categoryId.Value > 0) ? categoryId : null;
            int? validBrandId = (brandId.HasValue && brandId.Value > 0) ? brandId : null;

            decimal? validMinPrice = (minPrice.HasValue && minPrice.Value >= 0) ? minPrice : null;
            decimal? validMaxPrice = (maxPrice.HasValue && maxPrice.Value >= 0) ? maxPrice : null;

            if (validMinPrice.HasValue && validMaxPrice.HasValue && validMinPrice.Value > validMaxPrice.Value)
            {
                decimal temp = validMinPrice.Value;
                validMinPrice = validMaxPrice;
                validMaxPrice = temp;
            }

            string rawSort = (!string.IsNullOrWhiteSpace(sortBy) ? sortBy : sortOrder)?.Trim().ToLowerInvariant();
            string finalSort = (rawSort == "price_asc" || rawSort == "price_desc" || rawSort == "name_asc" || rawSort == "name_desc")
                ? rawSort
                : string.Empty;

            List<Products> result;
            try
            {
                var query = db.Products
                    .Include(p => p.Brands)
                    .Include(p => p.Categories)
                    .Where(p => p.IsActive == true);

                if (tokens.Count > 0)
                {
                    foreach (var token in tokens)
                    {
                        string t = token;
                        query = query.Where(p =>
                            p.ProductName.Contains(t) ||
                            (p.Brands != null && p.Brands.BrandName.Contains(t)) ||
                            (p.Categories != null && (p.Categories.CategoryName.Contains(t) || p.Categories.ParentType.Contains(t)))
                        );
                    }
                }

                if (validCategoryId.HasValue)
                {
                    query = query.Where(p => p.CategoryID == validCategoryId.Value);
                }

                if (validBrandId.HasValue)
                {
                    query = query.Where(p => p.BrandID == validBrandId.Value);
                }

                if (isWireless.HasValue)
                {
                    query = query.Where(p => p.IsWireless == isWireless.Value);
                }

                if (validMinPrice.HasValue && validMinPrice.Value > 0)
                {
                    query = query.Where(p => p.Price >= validMinPrice.Value);
                }

                if (validMaxPrice.HasValue && validMaxPrice.Value > 0)
                {
                    query = query.Where(p => p.Price <= validMaxPrice.Value);
                }

                switch (finalSort)
                {
                    case "price_asc":
                        query = query.OrderBy(p => p.Price);
                        break;
                    case "price_desc":
                        query = query.OrderByDescending(p => p.Price);
                        break;
                    case "name_asc":
                        query = query.OrderBy(p => p.ProductName);
                        break;
                    case "name_desc":
                        query = query.OrderByDescending(p => p.ProductName);
                        break;
                    default:
                        query = query.OrderByDescending(p => p.ProductID);
                        break;
                }

                result = query.ToList();
            }
            catch
            {
                result = new List<Products>();
            }

            ViewBag.Keyword = safeKeyword;
            ViewBag.CategoryId = validCategoryId;
            ViewBag.BrandId = validBrandId;
            ViewBag.IsWireless = isWireless;
            ViewBag.MinPrice = validMinPrice;
            ViewBag.MaxPrice = validMaxPrice;
            ViewBag.SortBy = finalSort;
            ViewBag.SortOrder = finalSort;

            return View(result);
        }

        public ActionResult Details(int? id)
        {
            if (!id.HasValue || id.Value <= 0)
            {
                return RedirectToAction("Index", "Home");
            }

            var product = db.Products
                .Include(p => p.Brands)
                .Include(p => p.Categories)
                .FirstOrDefault(p => p.ProductID == id.Value && p.IsActive == true);

            if (product == null)
            {
                return HttpNotFound();
            }

            var relatedProducts = db.Products
                .Include(p => p.Brands)
                .Include(p => p.Categories)
                .Where(p => p.IsActive == true && p.ProductID != product.ProductID && (p.CategoryID == product.CategoryID || p.BrandID == product.BrandID))
                .Take(4)
                .ToList();

            ViewBag.RelatedProducts = relatedProducts;

            return View(product);
        }

        public ActionResult About()
        {
            ViewBag.Message = "Hệ thống phân phối thiết bị âm thanh chính hãng AudioStore.";
            return View();
        }

        public ActionResult Contact()
        {
            ViewBag.Message = "Liên hệ với AudioStore.";
            return View();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                db.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}