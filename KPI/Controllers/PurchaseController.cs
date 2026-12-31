using KPI.Classes;
using KPI.Filters;
using KPILib;
using KPILib.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Mvc;

namespace KPI.Controllers
{
    [CustomAuthFilter("M_PO")]
    public class PurchaseController : CCSPLBaseController
    {
        // GET: Purchase
        public ActionResult GetAll()
        {
            var response = KPIAPIManager.GetAllPurchases();
            if (response.Response.ResponseCode == 200)
            {
                return View(response.data);
            }
            else
            {
                ViewBag.Error = response.Response.ResponseMsg;
                return View("Error");
            }
        }


        public ActionResult GetAllByRMID(int id)
        {
            var response = KPIAPIManager.GetAllByRMID(id);
            if (response.Response.ResponseCode == 200)
            {
                if (response.data.Count > 0)
                {
                    ViewBag.RMName = response.data.First().RawMaterialName;
                    ViewBag.TotalQty = " (" + response.data.Sum(x => x.Qty) + ")";
                }

                return View(response.data);
            }
            else
            {
                ViewBag.Error = response.Response.ResponseMsg;
                return View("Error");
            }
        }

        public ActionResult Get(int id)
        {
            ViewData["CompanyLocationID"] = new SelectList(new List<SelectListItem>(), "CompanyLocationID", "CompanyLocationName");
            ViewData["GST"] = new MultiSelectList(new List<SelectListItem>(), "LookUpValue", "LookUpValue");

            LookUpMasterResponse lookUpMaster = KPIAPIManager.GetLookUpData(ApplicationConstants.GSTType);
            if (lookUpMaster != null && lookUpMaster.Response != null)
            {
                ViewData["GST"] = BuildGstMultiSelectList(lookUpMaster, null);
            }
            var response = KPIAPIManager.GetPurchase(id);
            if (response.Response.ResponseCode == 200)
            {
                VendorMasterModelResponse masterModelResponse = KPIAPIManager.GetAllVendorData();
                ViewData["CompanyLocationID"] = new SelectList(masterModelResponse.data, "VendorId", "VendorName");
                var companyDropdownError = PopulateCompanyDropdowns(response.data);
                if (companyDropdownError != null)
                {
                    ViewBag.Error = companyDropdownError;
                    return View("Error");
                }
                //ViewBag.Locations = new SelectList(response.data.Locations, "Key", "Value");
                ViewBag.Materials = new SelectList(response.data.Materials, "Key", "Value");
                ViewData["GST"] = BuildGstMultiSelectList(lookUpMaster, response.data.GST);

                return View(response.data);
            }
            else
            {
                ViewBag.Error = response.Response.ResponseMsg;
                return View("Error");
            }
        }

        public ActionResult New()
        {
            ViewData["CompanyLocationID"] = new SelectList(new List<SelectListItem>(), "CompanyLocationID", "CompanyLocationName");
            ViewData["GST"] = new MultiSelectList(new List<SelectListItem>(), "LookUpValue", "LookUpValue");

            LookUpMasterResponse lookUpMaster = KPIAPIManager.GetLookUpData(ApplicationConstants.GSTType);
            if (lookUpMaster != null && lookUpMaster.Response != null)
            {
                ViewData["GST"] = BuildGstMultiSelectList(lookUpMaster, null);
            }

            var response = KPIAPIManager.GetPurchase(0);
            if (response.Response.ResponseCode == 200)
            {
                var companyDropdownError = PopulateCompanyDropdowns(response.data);
                if (companyDropdownError != null)
                {
                    ViewBag.Error = companyDropdownError;
                    return View("Error");
                }
                //ViewBag.Locations = new SelectList(response.data.Locations, "Key", "Value");
                ViewBag.Materials = new SelectList(response.data.Materials, "Key", "Value");
                ViewData["GST"] = BuildGstMultiSelectList(lookUpMaster, response.data.GST);
                return View(response.data);
            }
            else
            {
                ViewBag.Error = response.Response.ResponseMsg;
                return View("Error");
            }
        }

        [HttpGet]
        public ActionResult PurchaseLineItemsPartialAction(PurchaseDetails purchaseDetails)
        {
            purchaseDetails = purchaseDetails ?? new PurchaseDetails();
            var purchaseResponse = KPIAPIManager.GetPurchase(0);
            if (purchaseResponse == null || purchaseResponse.Response == null || purchaseResponse.Response.ResponseCode != 200)
            {
                return new HttpStatusCodeResult(500, purchaseResponse?.Response?.ResponseMsg ?? "Could not load raw materials.");
            }

            var productResponse = KPIAPIManager.GetAllProducts();
            if (productResponse == null || productResponse.Response == null || productResponse.Response.ResponseCode != 200)
            {
                return new HttpStatusCodeResult(500, productResponse?.Response?.ResponseMsg ?? "Could not load products.");
            }

            var lookUpMaster = KPIAPIManager.GetLookUpData(ApplicationConstants.ItemType);
            var itemTypes = EnsurePurchaseItemTypes(lookUpMaster?.lookupMasterList);
            var rawMaterialType = itemTypes.First(item => string.Equals(item.LookUpName, "RM", StringComparison.OrdinalIgnoreCase));
            var productType = itemTypes.First(item => string.Equals(item.LookUpName, "Product", StringComparison.OrdinalIgnoreCase));

            var items = new List<SelectListItem>();
            if (purchaseResponse.data?.Materials != null)
            {
                items.AddRange(purchaseResponse.data.Materials
                    .Where(item => item.Key > 0)
                    .Select(item => new SelectListItem
                    {
                        Value = rawMaterialType.LookUpValue + ":" + item.Key,
                        Text = "[Raw Material] " + item.Value
                    }));
            }
            items.AddRange(productResponse.data
                .Select(item => new SelectListItem
                {
                    Value = productType.LookUpValue + ":" + item.ProductID,
                    Text = "[Product] " + item.ProductName
                }));

            if (purchaseDetails.ProductID > 0)
            {
                purchaseDetails.ItemType = string.IsNullOrWhiteSpace(purchaseDetails.ItemType) ? productType.LookUpValue : purchaseDetails.ItemType;
                purchaseDetails.SelectedItemKey = productType.LookUpValue + ":" + purchaseDetails.ProductID;
            }
            else if (purchaseDetails.RawMatarialID > 0)
            {
                purchaseDetails.ItemType = string.IsNullOrWhiteSpace(purchaseDetails.ItemType) ? rawMaterialType.LookUpValue : purchaseDetails.ItemType;
                purchaseDetails.SelectedItemKey = rawMaterialType.LookUpValue + ":" + purchaseDetails.RawMatarialID;
            }

            ViewData["ItemType"] = new SelectList(itemTypes, "LookUpValue", "LookUpName", purchaseDetails.ItemType);
            ViewBag.Items = items;
            return PartialView("_PurchaseLineItems", purchaseDetails);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Add(PurchaseMaster purchase, FormCollection frm)
        {
            //int i = 0;
            //foreach(var c in frm.AllKeys)
            //{
            //    Response.Write("Key " + c + " : " + c[i].ToString() + "<br/>");
            //    i++;
            //}

            //return View();

            if (ModelState.IsValid)
            {
                //purchase.UserID = 1001;     //TODO: replace with UserID from session
                purchase.UserID = GetUserSessionID();     //TODO: replace with UserID from session
                purchase.GST = NormalizeMultiSelectValue(frm["GST"]);
                if (!NormalizePurchaseLineItems(purchase))
                {
                    ViewBag.Error = "Select a valid raw material or product for each line item.";
                    return View("Error");
                }
                //purchase.LineItems.Add(new KPILib.Models.PurchaseDetails { RawMatarialID = 1002, Qty = 8 });
                //purchase.LineItems.Add(new KPILib.Models.PurchaseDetails { RawMatarialID = 1003, Qty = 2 });

                var response = KPIAPIManager.AddPurchase(purchase);
                if (response.Response.ResponseCode == 200)
                {
                    return RedirectToAction("GetAll");
                }
                else
                {
                    ViewBag.Error = response.Response.ResponseMsg;
                    return View("Error");
                }
            }
            else
            {
                ViewBag.Error = "Data provided is not valid";
                return View("Error");
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Edit(KPILib.Models.PurchaseMaster purchase, FormCollection frm)
        {
            if (ModelState.IsValid)
            {
                purchase.GST = NormalizeMultiSelectValue(frm["GST"]);
                if (!NormalizePurchaseLineItems(purchase))
                {
                    ViewBag.Error = "Select a valid raw material or product for each line item.";
                    return View("Error");
                }
                var response = KPIAPIManager.EditPurchase(purchase);
                if (response.Response.ResponseCode == 200)
                {
                    return RedirectToAction("GetAll");
                }
                else
                {
                    ViewBag.Error = response.Response.ResponseMsg;
                    return View("Error");
                }
            }
            else
            {
                ViewBag.Error = "Data provided is not valid";
                return View("Error");
            }
        }

        [HttpGet]
        public ActionResult GetCompanyLocations(int id)
        {
            if (id <= 0)
            {
                return new HttpStatusCodeResult(400, "Select a company to load its locations.");
            }

            var response = KPIAPIManager.GetAllCompanyLocations(id);
            if (response == null || response.Response == null || response.Response.ResponseCode != 200 || response.data == null)
            {
                return new HttpStatusCodeResult(500, response?.Response?.ResponseMsg ?? "Could not load company locations.");
            }

            var locations = response.data.Select(location => new
            {
                location.CompanyLocationID,
                location.LocationName
            }).ToList();
            return Json(locations, JsonRequestBehavior.AllowGet);
        }

        [HttpPost]
        public ActionResult GetVendorWithLocationData(string vendorType)
        {
            VendorMasterModelResponse vendorMasterModel = KPIAPIManager.GetAllVendorData();

            if (vendorMasterModel != null && vendorMasterModel.Response.ResponseCode == 200)
            {
                vendorMasterModel.data = vendorMasterModel.data.Where(z => z.VendorType == vendorType).ToList();
                vendorMasterModel.data.ForEach(item =>
                {
                    item.VendorName += $" [{item.Address}]";
                });
            }
            return Json(vendorMasterModel.data);
        }

        [HttpPost]
        public ActionResult ValidatePONumber(string poNumber, int purchaseID)
        {
            var response = KPIAPIManager.ValidatePONumber(poNumber, purchaseID);
            return Json(response);
        }

        [HttpGet]
        public ActionResult PrintPurchase(int id)
        {
            var response = KPIAPIManager.GetPurchase(id);
            if (response.Response.ResponseCode == 200)
            {
                return View(response.data);
            }
            else
            {
                ViewBag.Error = response.Response.ResponseMsg;
                return View("Error");
            }
        }

        private static bool NormalizePurchaseLineItems(PurchaseMaster purchase)
        {
            var lookUpMaster = KPIAPIManager.GetLookUpData(ApplicationConstants.ItemType);
            if (lookUpMaster == null || lookUpMaster.Response == null || lookUpMaster.Response.ResponseCode != 200)
            {
                return false;
            }

            var itemTypes = EnsurePurchaseItemTypes(lookUpMaster.lookupMasterList);
            var rawMaterialType = itemTypes.First(item => string.Equals(item.LookUpName, "RM", StringComparison.OrdinalIgnoreCase)).LookUpValue;
            var productType = itemTypes.First(item => string.Equals(item.LookUpName, "Product", StringComparison.OrdinalIgnoreCase)).LookUpValue;

            foreach (var item in purchase.LineItems ?? new List<PurchaseDetails>())
            {
                if (string.IsNullOrWhiteSpace(item.SelectedItemKey))
                {
                    if (item.RawMatarialID == 0 && item.ProductID == 0)
                    {
                        continue;
                    }

                    return false;
                }

                var parts = item.SelectedItemKey.Split(':');
                int itemId;
                if (parts.Length != 2 || !int.TryParse(parts[1], out itemId) || itemId <= 0 ||
                    string.IsNullOrWhiteSpace(item.ItemType))
                {
                    return false;
                }

                if (string.Equals(parts[0], rawMaterialType, StringComparison.Ordinal))
                {
                    item.RawMatarialID = itemId;
                    item.ProductID = 0;
                }
                else if (string.Equals(parts[0], productType, StringComparison.Ordinal))
                {
                    item.ProductID = itemId;
                    item.RawMatarialID = 0;
                }
                else
                {
                    return false;
                }
            }

            return true;
        }

        private static List<LookUpMasterModel> EnsurePurchaseItemTypes(List<LookUpMasterModel> items)
        {
            var result = items != null ? new List<LookUpMasterModel>(items) : new List<LookUpMasterModel>();
            if (!result.Any(item => string.Equals(item.LookUpName, "RM", StringComparison.OrdinalIgnoreCase)))
            {
                result.Add(new LookUpMasterModel { LookUpValue = "RM", LookUpName = "RM" });
            }
            if (!result.Any(item => string.Equals(item.LookUpName, "Product", StringComparison.OrdinalIgnoreCase)))
            {
                result.Add(new LookUpMasterModel { LookUpValue = "Product", LookUpName = "Product" });
            }

            return result;
        }

        private string PopulateCompanyDropdowns(PurchaseMaster purchase)
        {
            var companiesResponse = KPIAPIManager.GetAllCompanyList();
            if (companiesResponse == null || companiesResponse.Response == null || companiesResponse.Response.ResponseCode != 200)
            {
                return companiesResponse?.Response?.ResponseMsg ?? "Could not load companies.";
            }

            ViewData["CompanyID"] = new SelectList(companiesResponse.data, "CompanyID", "CompanyName", purchase.CompanyID);

            var locations = new List<CompanyLocation>();
            if (purchase.CompanyID.HasValue)
            {
                var locationsResponse = KPIAPIManager.GetAllCompanyLocations(purchase.CompanyID.Value);
                if (locationsResponse == null || locationsResponse.Response == null || locationsResponse.Response.ResponseCode != 200 || locationsResponse.data == null)
                {
                    return locationsResponse?.Response?.ResponseMsg ?? "Could not load company locations.";
                }

                locations = locationsResponse.data;
            }

            ViewData["CompanyLocationMasterID"] = new SelectList(locations, "CompanyLocationID", "LocationName", purchase.CompanyLocationMasterID);
            return null;
        }

        private MultiSelectList BuildGstMultiSelectList(LookUpMasterResponse lookUpMaster, string selectedGst)
        {
            var items = lookUpMaster != null && lookUpMaster.lookupMasterList != null
                ? lookUpMaster.lookupMasterList
                : new List<LookUpMasterModel>();
            var selectedValues = SplitMultiSelectValue(selectedGst);
            return new MultiSelectList(items, "LookUpValue", "LookUpName", selectedValues);
        }

        private static IEnumerable<string> SplitMultiSelectValue(string value)
        {
            return string.IsNullOrWhiteSpace(value)
                ? Enumerable.Empty<string>()
                : value.Split(',').Select(x => x.Trim()).Where(x => !string.IsNullOrWhiteSpace(x));
        }

        private static string NormalizeMultiSelectValue(string value)
        {
            return string.Join(",", SplitMultiSelectValue(value));
        }

    }
}