using KPILib.Models;
using KPIWebAPI.AuthFilters;
using KPIWebAPI.Classes;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Mail;
using System.Threading.Tasks;
using System.Web;
using System.Web.Http;

namespace KPIWebAPI.Controllers
{
    [CustomAuthFilter("M_PO")]
    public class PurchaseAPIController : CCSPLBaseAPIController
    {
        // GET: PurchaseAPI
        public IHttpActionResult GetAll()
        {
            var returnValue = new PurchaseMastersResponse();

            try
            {
                var data = db.PurchaseMasters.OrderBy(pm => pm.DelieveryDueDate == null)   // Nulls last
                                                    .ThenBy(pm => pm.DelieveryDueDate) // Order by date
                                                    .ThenBy(pm => pm.PONumber == null) // Then by PO number
                                                    .ThenBy(pm => pm.PONumber) // Then by PO number
                                                    .ToList();
                var companyLocationIds = data
                    .Where(purchase => purchase.CompanyLocationMasterID.HasValue)
                    .Select(purchase => purchase.CompanyLocationMasterID.Value)
                    .Distinct()
                    .ToList();
                var companyLocations = (from location in db.CompanyLocationMasters
                                        join company in db.CompanyMasters on location.CompanyID equals company.CompanyID
                                        where companyLocationIds.Contains(location.CompanyLocationID)
                                        select new
                                        {
                                            location.CompanyLocationID,
                                            location.CompanyID,
                                            company.CompanyName,
                                            location.LocationName,
                                            location.Address
                                        }).ToList()
                    .ToDictionary(location => location.CompanyLocationID);

                foreach (var obj in data)
                {
                    var o = mapper.Map<PurchaseMaster, KPILib.Models.PurchaseMaster>(obj);
                    if (obj.CompanyID.HasValue && obj.CompanyLocationMasterID.HasValue &&
                        companyLocations.TryGetValue(obj.CompanyLocationMasterID.Value, out var selectedLocation) &&
                        selectedLocation.CompanyID == obj.CompanyID.Value)
                    {
                        o.Consignee = selectedLocation.CompanyName + " - " + selectedLocation.LocationName;
                        o.ConsigneeAddress = selectedLocation.Address;
                    }
                    //o.CompanyLocation = obj.CompanyLocationMaster.CompanyMaster.CompanyName + " [" + obj.CompanyLocationMaster.LocationName + "]";
                    VendorMaster vendorMaster = CommonFunctions.GetVendorDetailsFromId(o.CompanyLocationID);
                    if (vendorMaster != null)
                    {
                        o.CompanyLocation = vendorMaster.VendorName + " [" + vendorMaster.Address + "]";
                    }
                    o.Status = obj.PurchaseStatusMaster.PurchaseStatus;
                    o.User = obj.UserMaster.Username;
                    if (!string.IsNullOrEmpty(obj.GST))
                    {
                        string[] result = obj.GST.Split(',');

                        var names = result
                            .Select(item => CommonFunctions.GetLookUpMasterDataFromLookupCode(item))
                            .Where(lookUpMaster => lookUpMaster != null)
                            .Select(lookUpMaster => lookUpMaster.LookUpName);

                        o.GST = string.Join(",", names);
                    }
                    returnValue.data.Add(o);
                }

                returnValue.Response.IsSuccessful();
            }
            catch (Exception ex)
            {
                //TODO error handling
                returnValue.Response.ResponseMsg = ex.Message;
                CommonLogger.Error(ex, ex.Message);
            }

            return Json(returnValue);
        }

        // GET: PurchaseAPI
        public IHttpActionResult GetAllByRMID(int id)
        {
            var returnValue = new PurchaseMastDetailsResponse();

            try
            {
                var data = from pd in db.PurchaseDetails
                           from pm in db.PurchaseMasters
                           from comp in db.CompanyMasters
                           from comploc in db.CompanyLocationMasters
                           from rm in db.RawMaterialMasters
                           from usr in db.UserMasters
                           where
                                pd.PurchaseID == pm.PurchaseID &&
                                pm.CompanyLocationID == comploc.CompanyLocationID &&
                                comploc.CompanyID == comp.CompanyID &&
                                pd.RawMatarialID == rm.RawMaterialID &&
                                pm.UserID == usr.UserID &&
                                pm.PurchaseStatusID < ((int)enumPurchaseStatus.Full_Rcvd__Closed) &&
                                pd.RawMatarialID == id &&
                                pd.Qty > pd.RcvdQty
                           select new
                           {
                               pd.PurchaseDetailsID,
                               pm.PurchaseDate,
                               pm.PurchaseID,
                               pm.PONumber,
                               CompanyLocation = comp.CompanyName + " [" + comploc.LocationName + "]",
                               //PurchaseDetailsInstructions = pd.Instructions.Replace("\n", "<br/>"),
                               //PurchaseMasterInstructions = pm.Instructions.Replace("\n", "<br/>"),
                               PurchaseDetailsInstructions = pd.Instructions.Replace("\n", "..."),
                               PurchaseMasterInstructions = pm.Instructions.Replace("\n", "..."),
                               Qty = pd.Qty,    // * RM_BAG_CAPACITY,
                               RawMaterialID = pd.RawMatarialID.Value,
                               RawMaterialName = rm.RawMaterialName,
                               Status = pm.PurchaseStatusMaster.PurchaseStatus,
                               User = usr.Username
                           };

                //var data = db.PurchaseDetails.Where(x => x.PurchaseMaster.PurchaseStatusID < ((int)enumPurchaseStatus.Full_Rcvd__Closed) && x.RawMatarialID == id && x.Qty > x.RcvdQty).OrderByDescending(x => x.PurchaseID);
                foreach (var obj in data)
                {
                    var o = new PurchaseMastDetail()
                    {
                        PurchaseDetailsID = obj.PurchaseDetailsID,
                        CompanyLocation = obj.CompanyLocation,
                        PurchaseDate = obj.PurchaseDate,
                        PurchaseDetailsInstructions = obj.PurchaseDetailsInstructions,
                        PurchaseID = obj.PurchaseID,
                        PONumber = obj.PONumber,
                        PurchaseMasterInstructions = obj.PurchaseMasterInstructions,
                        Qty = obj.Qty,
                        RawMaterialID = obj.RawMaterialID,
                        RawMaterialName = obj.RawMaterialName,
                        Status = obj.Status,
                        User = obj.User

                        //PurchaseDetailsID = obj.PurchaseDetailsID,
                        //CompanyLocation = obj.PurchaseMaster.CompanyLocationMaster.CompanyMaster.CompanyName + " [" + obj.PurchaseMaster.CompanyLocationMaster.LocationName + "]",
                        //PurchaseDate = obj.PurchaseMaster.PurchaseDate,
                        //PurchaseDetailsInstructions = obj.Instructions.Replace("\n", "<br/>"),
                        //PurchaseID = obj.PurchaseID,
                        //PurchaseMasterInstructions = obj.PurchaseMaster.Instructions.Replace("\n", "<br/>"),
                        //Qty = obj.Qty * RM_BAG_CAPACITY,
                        //RawMaterialID = obj.RawMatarialID,
                        //RawMaterialName = obj.RawMaterialMaster.RawMaterialName,
                        //Status = obj.PurchaseMaster.PurchaseStatusMaster.PurchaseStatus,
                        //User = obj.PurchaseMaster.UserMaster.Username
                    };

                    returnValue.data.Add(o);
                }

                returnValue.Response.IsSuccessful();
            }
            catch (Exception ex)
            {
                //TODO error handling
                returnValue.Response.ResponseMsg = ex.Message;
                CommonLogger.Error(ex, ex.Message);
            }

            return Json(returnValue);
        }

        // GET api/values/5
        public IHttpActionResult Get(int id)
        {
            var returnValue = new PurchaseMasterResponse();

            try
            {
                #region get all Locations for ddl
                //TODO: 101 = Vendors
                //var Locations = db.CompanyLocationMasters.Where(x => !x.CompanyMaster.IsDiscontinued && x.CompanyMaster.CompanyTypeID == 101).Where(x => !x.IsDiscontinued).OrderBy(x => x.CompanyMaster.CompanyName).OrderBy(x => x.LocationName).ToList();
                //List<KPILib.Models.KeyValuePair> compLocations = new List<KPILib.Models.KeyValuePair>();
                //foreach (var obj in Locations)
                //{
                //    var o = new KeyValuePair { Key = obj.CompanyLocationID, Value = obj.CompanyMaster.CompanyName + " [" + obj.LocationName + "]" };
                //    compLocations.Add(o);
                //}
                #endregion

                #region get all RawMaterial for ddl
                var Materials = db.RawMaterialMasters.Where(x => !x.IsDiscontinued).OrderBy(x => x.RawMaterialName).ToList();
                List<KeyValuePair> materials = new List<KeyValuePair>();
                foreach (var obj in Materials)
                {
                    var o = new KeyValuePair { Key = obj.RawMaterialID, Value = obj.RawMaterialName };
                    materials.Add(o);
                }
                materials.Insert(0, new KeyValuePair { Key = 0, Value = "--Select Raw Material--" });

                #endregion

                var data = db.PurchaseMasters.SingleOrDefault(x => x.PurchaseID == id);
                if (data != null)
                {
                    VendorMaster vendorMaster = CommonFunctions.GetVendorDetailsFromId(data.CompanyLocationID);

                    var o = mapper.Map<PurchaseMaster, KPILib.Models.PurchaseMaster>(data);
                    if (data.CompanyID.HasValue && data.CompanyLocationMasterID.HasValue)
                    {
                        var consigneeDetails = (from company in db.CompanyMasters
                                                join location in db.CompanyLocationMasters on company.CompanyID equals location.CompanyID
                                                where company.CompanyID == data.CompanyID.Value &&
                                                      location.CompanyLocationID == data.CompanyLocationMasterID.Value
                                                select new
                                                {
                                                    company.CompanyName,
                                                    location.LocationName,
                                                    location.Address
                                                }).SingleOrDefault();

                        if (consigneeDetails != null)
                        {
                            o.Consignee = consigneeDetails.CompanyName + " - " + consigneeDetails.LocationName;
                            o.ConsigneeAddress = consigneeDetails.Address;
                        }
                    }

                    //o.Locations = compLocations;
                    o.Materials = materials;
                    o.Status = data.PurchaseStatusMaster.PurchaseStatus;
                    o.User = data.UserMaster.Username;
                    o.Consignor = vendorMaster?.VendorName;
                    o.CompanyLocation = vendorMaster?.Address;
                    o.FinalAmountInWords = CommonFunctions.ConvertAmountToWords(data.FinalAmount ?? 0);

                    if (!string.IsNullOrEmpty(data.GST))
                    {
                        string[] result = data.GST.Split(',');

                        var names = result
                            .Select(item => CommonFunctions.GetLookUpMasterDataFromLookupCode(item))
                            .Where(lookUpMaster => lookUpMaster != null)
                            .Select(lookUpMaster => lookUpMaster.LookUpName);

                        o.GSTName = string.Join(",", names);
                    }

                    foreach (var item in data.PurchaseDetails)
                    {
                        var lineItem = mapper.Map<PurchaseDetail, KPILib.Models.PurchaseDetails>(item);
                        lineItem.RawMatarialName = item.RawMatarialID.HasValue
                            ? item.RawMaterialMaster.RawMaterialName
                            : db.ProductMasters.Where(product => product.ProductID == item.ProductID).Select(product => product.ProductName).Single();
                        if (!string.IsNullOrEmpty(item.ItemType))
                        {
                            lineItem.ItemTypeName = CommonFunctions.GetLookUpMasterDataFromLookupCode(item.ItemType)?.LookUpName;
                        }
                        o.LineItems.Add(lineItem);
                    }
                    //if (o.LineItems.Count < 5)
                    //{
                    //    for (int i = o.LineItems.Count + 1; i <= 5; i++)
                    //    {
                    //        o.LineItems.Add(new PurchaseDetails());
                    //    }
                    //}

                    returnValue.data = o;
                }
                else
                {
                    var nextPurchaseId = (db.PurchaseMasters.Select(x => (int?)x.PurchaseID).Max() ?? 0) + 1;
                    var o = new KPILib.Models.PurchaseMaster() { LineItems = new List<PurchaseDetails>(), Materials = materials, PONumber = nextPurchaseId.ToString() };
                    o.LineItems.Add(new PurchaseDetails());

                    if (o.LineItems.Count < 5)
                    {
                        for (int i = o.LineItems.Count; i <= 5; i++)
                        {
                            o.LineItems.Add(new PurchaseDetails());
                        }
                    }

                    returnValue.data = o;
                }

                returnValue.Response.IsSuccessful();
            }
            catch (Exception ex)
            {
                //TODO error handling
                returnValue.Response.ResponseMsg = ex.Message;
                CommonLogger.Error(ex, ex.Message);
            }

            return Json(returnValue);
        }

        public IHttpActionResult Add(KPILib.Models.PurchaseMaster data)
        {
            var returnValue = new PurchaseMasterResponse();

            try
            {
                if (!HasValidCompanyLocation(data.CompanyID, data.CompanyLocationMasterID))
                {
                    returnValue.Response.ResponseCode = 400;
                    returnValue.Response.ResponseMsg = "Select an active company and a location belonging to that company.";
                    return Json(returnValue);
                }

                if (!HasValidPurchaseItems(data.LineItems))
                {
                    returnValue.Response.ResponseCode = 400;
                    returnValue.Response.ResponseMsg = "Each purchase line must select exactly one valid raw material or product.";
                    return Json(returnValue);
                }

                var o = mapper.Map<KPILib.Models.PurchaseMaster, PurchaseMaster>(data);
                foreach (var item in data.LineItems.Where(x => x.RawMatarialID != 0 || x.ProductID != 0))
                {
                    var isProduct = item.ProductID > 0;
                    o.PurchaseDetails.Add(new PurchaseDetail
                    {
                        RawMatarialID = isProduct ? (int?)null : item.RawMatarialID,
                        ProductID = isProduct ? (int?)item.ProductID : null,
                        ItemType = item.ItemType,
                        RMGrade = item.RMGrade,
                        Qty = item.Qty
                    });
                }
                o.Instructions += "";

                //o.AddedOn = DateTime.Now;
                //o.LastModifiedOn = DateTime.Now;

                db.PurchaseMasters.Add(o);
                db.SaveChanges();

                returnValue.data = data;
                returnValue.data.PurchaseID = o.PurchaseID;

                //Need to discuss on this point to sendmail method

                //var po = db.PurchaseMasters.Where(x => x.PurchaseID == o.PurchaseID).Select(x => new { x.PurchaseID, x.UserMaster.Username, UserEmail = x.UserMaster.Email }).FirstOrDefault();

                //VendorMaster vendorMaster = CommonFunctions.GetVendorDetailsFromId(o.CompanyLocationID);

                //Dictionary<string, string> key_vals = new Dictionary<string, string>();
                //key_vals.Add("%NAME%", vendorMaster.VendorName);
                //key_vals.Add("%PO_NO%", po.PurchaseID.ToString());
                //key_vals.Add("%USER%", po.Username);
                //key_vals.Add("%USER_EMAIL%", po.UserEmail);

                //SendEmail(vendorMaster.VendorName, po.Email, po.PurchaseID, key_vals);

                returnValue.Response.IsSuccessful();
            }
            catch (Exception ex)
            {
                //TODO error handling
                returnValue.Response.ResponseMsg = ex.Message;
                CommonLogger.Error(ex, ex.Message);
            }

            return Json(returnValue);
        }

        public IHttpActionResult Edit(KPILib.Models.PurchaseMaster data)
        {
            var returnValue = new PurchaseMasterResponse();

            try
            {
                var o = db.PurchaseMasters.SingleOrDefault(x => x.PurchaseID == data.PurchaseID);
                if (o != null)
                {
                    if (!HasValidCompanyLocation(data.CompanyID, data.CompanyLocationMasterID))
                    {
                        returnValue.Response.ResponseCode = 400;
                        returnValue.Response.ResponseMsg = "Select an active company and a location belonging to that company.";
                        return Json(returnValue);
                    }

                    o.PONumber = data.PONumber;
                    o.CompanyLocationID = data.CompanyLocationID;
                    o.CompanyID = data.CompanyID;
                    o.CompanyLocationMasterID = data.CompanyLocationMasterID;
                    o.Instructions = data.Instructions;
                    o.PurchaseDate = data.PurchaseDate;
                    o.DelieveryDueDate = data.DelieveryDueDate;
                    o.Rate = data.Rate;
                    o.Discount = data.Discount;
                    o.GST = data.GST;
                    o.Qty = data.Qty;
                    o.Amount = data.Amount;
                    o.FinalAmount = data.FinalAmount;
                    o.ClientReferenceNo = data.ClientReferenceNo;
                    o.TermsOfDelivery = data.TermsOfDelivery;
                    o.Instructions = !string.IsNullOrEmpty(data.Instructions) ? data.Instructions : "";
                    o.PurchaseStatusID = 10;    //Ack Pending
                    if (!HasValidPurchaseItems(data.LineItems))
                    {
                        returnValue.Response.ResponseCode = 400;
                        returnValue.Response.ResponseMsg = "Each purchase line must select exactly one valid raw material or product.";
                        return Json(returnValue);
                    }

                    //o.PurchaseDetails.Clear();

                    //foreach (var item in o.PurchaseDetails.ToList())
                    //    //o.PurchaseDetails.Remove(item);
                    //    db.Entry(item).State = System.Data.Entity.EntityState.Deleted;

                    foreach (var item in data.LineItems.Where(x => x.RawMatarialID != 0 || x.ProductID != 0))
                    {
                        var isProduct = item.ProductID > 0;
                        if (item.PurchaseDetailsID == 0)
                        {
                            o.PurchaseDetails.Add(new PurchaseDetail
                            {
                                RawMatarialID = isProduct ? (int?)null : item.RawMatarialID,
                                ProductID = isProduct ? (int?)item.ProductID : null,
                                ItemType = item.ItemType,
                                RMGrade = item.RMGrade,
                                Qty = item.Qty,
                                Instructions = item.Instructions
                            });
                        }
                        else
                        {
                            var existingItem = o.PurchaseDetails.FirstOrDefault(x => x.PurchaseDetailsID == item.PurchaseDetailsID);
                            if (existingItem != null)
                            {
                                existingItem.RawMatarialID = isProduct ? (int?)null : item.RawMatarialID;
                                existingItem.ProductID = isProduct ? (int?)item.ProductID : null;
                                existingItem.ItemType = item.ItemType;
                                existingItem.RMGrade = item.RMGrade;
                                existingItem.Qty = item.Qty;
                                existingItem.Instructions = item.Instructions;
                                db.Entry(existingItem).State = System.Data.Entity.EntityState.Modified;
                            }
                        }
                    }

                    db.Entry(o).State = System.Data.Entity.EntityState.Modified;
                    db.SaveChanges();

                    returnValue.data = data;
                    returnValue.data.PurchaseID = o.PurchaseID;

                    //Need to confirm for email as it require emailid field in VendorMaster table
                    //var po = db.PurchaseMasters.Where(x => x.PurchaseID == o.PurchaseID).Select(x => new { x.PurchaseID, x.CompanyLocationMaster.ContactPerson, x.CompanyLocationMaster.Email, x.UserMaster.Username, UserEmail = x.UserMaster.Email }).FirstOrDefault();

                    //Dictionary<string, string> key_vals = new Dictionary<string, string>();
                    //key_vals.Add("%NAME%", po.ContactPerson);
                    //key_vals.Add("%PO_NO%", po.PurchaseID.ToString());
                    //key_vals.Add("%USER%", po.Username);
                    //key_vals.Add("%USER_EMAIL%", po.UserEmail);

                    //SendEmail(po.ContactPerson, po.Email, po.PurchaseID, key_vals);

                    returnValue.Response.IsSuccessful();
                }

                returnValue.data = data;
                returnValue.Response.IsSuccessful();
            }
            catch (Exception ex)
            {
                //TODO error handling
                returnValue.Response.ResponseMsg = ex.Message;
                CommonLogger.Error(ex, ex.Message);
            }

            return Json(returnValue);
        }

        private bool HasValidCompanyLocation(int? companyId, int? companyLocationId)
        {
            if (!companyId.HasValue || !companyLocationId.HasValue ||
                !CommonFunctions.GetCompanyMasterList().Any(company => company.CompanyID == companyId.Value))
            {
                return false;
            }

            return db.CompanyLocationMasters.Any(location =>
                location.CompanyLocationID == companyLocationId.Value &&
                location.CompanyID == companyId.Value &&
                !location.IsDiscontinued);
        }

        private static bool HasValidPurchaseItems(IEnumerable<KPILib.Models.PurchaseDetails> items)
        {
            return items != null && items.All(item => item != null &&
                (item.ProductID > 0 && item.RawMatarialID == 0 && !string.IsNullOrWhiteSpace(item.ItemType)) ||
                (item.RawMatarialID > 0 && item.ProductID == 0 && !string.IsNullOrWhiteSpace(item.ItemType)) ||
                (item.ProductID == 0 && item.RawMatarialID == 0));
        }

        [HttpGet]
        public IHttpActionResult ValidatePONumber(string poNumber, int purchaseID)
        {
            var returnValue = new PurchaseMasterResponse();
            try
            {
                var exists = db.PurchaseMasters.Any(x => x.PONumber == poNumber && x.PurchaseID != purchaseID);
                if (exists)
                {
                    returnValue.Response.ResponseCode = 400;
                    returnValue.Response.ResponseMsg = "PO Number already exists. Please use a different PO Number.";
                }
                else
                {
                    returnValue.Response.IsSuccessful();
                }
            }
            catch (Exception ex)
            {
                //TODO error handling
                returnValue.Response.ResponseMsg = ex.Message;
                CommonLogger.Error(ex, ex.Message);
            }
            return Json(returnValue);
        }

        private string GetGstDisplayName(string gstCodes)
        {
            var codes = string.IsNullOrWhiteSpace(gstCodes)
                ? new List<string>()
                : gstCodes.Split(',').Select(x => x.Trim()).Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
            if (codes.Count == 0)
            {
                return string.Empty;
            }

            var lookups = db.LookUpMasters
                .Where(x => codes.Contains(x.LookUpValue))
                .ToList()
                .ToDictionary(x => x.LookUpValue, x => x.LookUpName);

            return string.Join(", ", codes.Select(x => lookups.ContainsKey(x) ? lookups[x] : x));
        }
        private async Task<string> SendEmail(string TO_NAME, string TO_EMAIL, int PO_ID, Dictionary<string, string> keyValuePairs)
        {
            await Task.Delay(100); // Simulate async work
            string response = "";

            //StringBuilder sb = new StringBuilder();
            //sb.AppendLine("Sending Emails...<br/>");
            ////Response.Flush();

            try
            {
                FileInfo file = new FileInfo(HttpContext.Current.Server.MapPath(@"~/Templates/EMAIL_PO_INVITE.txt"));
                StreamReader reader = file.OpenText();
                string emailBody = reader.ReadToEnd();
                reader.Close();

                foreach (var item in keyValuePairs)
                {
                    emailBody = emailBody.Replace(item.Key, item.Value);
                }

                MailMessage mailMessage = new MailMessage();
                mailMessage.From = new MailAddress(ConfigurationManager.AppSettings["smtpUser"], ConfigurationManager.AppSettings["smtpUserName"]);
                mailMessage.Sender = new MailAddress(ConfigurationManager.AppSettings["smtpUser"]);
                mailMessage.To.Add(new MailAddress(TO_EMAIL, TO_NAME));
                mailMessage.CC.Add(new MailAddress(ConfigurationManager.AppSettings["CC1"]));
                mailMessage.Subject = "Our new PO no. " + PO_ID.ToString() + "...";
                mailMessage.Body = emailBody;
                //mailMessage.IsBodyHtml = true;

                //var filename = db.Judgments.SingleOrDefault(x => x.UniqueID == eml.UniqueID).CitationDetails;

                //FileInfo file = new FileInfo(HttpContext.Current.Server.MapPath(@"~\Drafts\" + filename + ".pdf"));
                //mailMessage.Attachments.Add(new Attachment(file.FullName));

                string host = ConfigurationManager.AppSettings["host"];
                int port = Convert.ToInt32(ConfigurationManager.AppSettings["port"]);
                SmtpClient smtp = new SmtpClient(host, port);

                //bool enableDefaultCredentials = Convert.ToBoolean(ConfigurationManager.AppSettings["enableDefaultCredentials"]);
                smtp.UseDefaultCredentials = true; // enableDefaultCredentials;//true;
                                                   //SmtpClient smtp = new SmtpClient("smtp.gmail.com", 587);

                mailMessage.Priority = MailPriority.High;
                //smtp.Credentials = new NetworkCredential("usuthar13@gmail.com", "8087298675");
                string smtpUser = ConfigurationManager.AppSettings["smtpUser"];
                string smtpPassword = ConfigurationManager.AppSettings["smtpPassword"];
                smtp.Credentials = new NetworkCredential(smtpUser, smtpPassword);

                //bool enableSSL = Convert.ToBoolean(ConfigurationManager.AppSettings["enableSSL"]);
                //smtp.EnableSsl = enableSSL;

                smtp.EnableSsl = true;

                smtp.Send(mailMessage);

                response = "SUCCESS";

                //eml.RequestStatus = "CL";
                //eml.Notes += "Sent to " + eml.EmailID + " on " + DateTime.Now.ToString("dd-MMM-yyyy HH:mm:ss") + "\n";

                //sb.AppendLine(eml.To + " | SENT<br/>");
                ////Response.Flush();
            }
            catch (Exception e)
            {
                //eml.Notes += e.Message + "\n";

                //LogException(e.Message);

                //sb.AppendLine(eml.To + " | " + e.Message + "<br/>");
                ////Response.Flush();
                ///

                response = e.Message;
            }

            //db.SubmitChanges();

            //divStatus.InnerHtml = sb.ToString();

            return response;
        }
    }
}