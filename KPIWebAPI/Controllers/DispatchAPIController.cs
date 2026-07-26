using KPILib;
using KPILib.Models;
using KPIWebAPI.AuthFilters;
using KPIWebAPI.Classes;
using Microsoft.Ajax.Utilities;
using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Transactions;
using System.Web.Http;

namespace KPIWebAPI.Controllers
{
    [CustomAuthFilter("M_OpenSales")]
    public class DispatchAPIController : CCSPLBaseAPIController
    {
        public IHttpActionResult GetAll(int id)
        {
            var returnValue = new SalesDispatchMasterResponse();

            try
            {
                var data = db.SalesDetails.Where(x => x.SalesStatusID < (int)enumSalesStatus.Completed_Closed && x.QtyBal > 0).OrderByDescending(x => x.SalesID);

                if (id == 1)
                {
                    data = db.SalesDetails.Where(x => x.SalesStatusID == (int)enumSalesStatus.Completed_Closed).OrderByDescending(x => x.SalesID);
                }

                foreach (var obj in data)
                {
                    Company companyLocation = CommonFunctions.GetCompanyLocationById(obj.SalesMaster.CompanyLocationID);

                    SalesDispatchMaster sdm = new SalesDispatchMaster
                    {
                        SalesID = obj.SalesID,
                        SalesDate = obj.SalesMaster.SalesDate,
                        UserID = obj.SalesMaster.UserID,
                        User = obj.SalesMaster.UserMaster.Username,
                        CompanyLocationID = obj.SalesMaster.CompanyLocationID, // This is the CompanyLocationID from SalesMaster, not from CompanyLocationMaster, we need to rename it as CompanyId
                        CompanyLocation = companyLocation?.CompanyName + " [" + companyLocation?.LocationName + "]",
                        Instructions = obj.SalesMaster.Instructions,
                        SalesStatusID = obj.SalesStatusID,
                        Status = obj.SalesMaster.SalesStatusMaster.SalesStatus,
                        Item = new SalesDispatchItem
                        {
                            SalesDetailsID = obj.SalesDetailsID,
                            SalesID = obj.SalesID,
                            ProductID = obj.ProductID,
                            ProductName = obj.ProductMaster.ProductName,
                            Instructions = obj.Instructions,
                            QtyBooked = obj.Qty,
                            QtyBlocked = obj.QtyBlocked,
                            QtyToDispatch = obj.QtyToDispatch,
                            QtyDispatched = obj.SalesDispatchDetails.Sum(x => x.DispatchQty),      //replace with dispatched qty
                            QtyBal = obj.QtyBal,
                            //QtyAvailable = (int)obj.ProductMaster.ProductInventoryMasters.Sum(x => x.Qty) - db.SalesDetails.Where(x => x.ProductID == obj.ProductID).Sum(x => x.QtyBlocked + x.QtyToDispatch),
                            QtyAvailable = Math.Max(0, (int)obj.ProductMaster.ProdReadyStoreds.Sum(x => x.Qty) - db.SalesDetails.Where(x => x.ProductID == obj.ProductID).Sum(x => x.QtyBlocked + x.QtyToDispatch)),
                            QtyToProduce = obj.ProductionPrograms.Where(x => x.ProductID == obj.ProductID && x.SalesDetailsID == obj.SalesDetailsID && x.ProductQtyCompleted == 0 && x.InProductionQty == 0).Sum(x => x.ProductQty),
                            QtyInProduction = obj.ProductionPrograms.Where(x => x.ProductID == obj.ProductID && x.SalesDetailsID == obj.SalesDetailsID).Sum(x => x.InProductionQty),
                        },
                        //LineItems = new List<SalesDispatchItem>()
                    };

                    //foreach (var itm in obj.SalesMaster.SalesDetails.Where(x => x.SalesStatusID != obj.SalesStatusID))
                    //{
                    //    sdm.LineItems.Add(new SalesDispatchItem { ProductID = itm.ProductID, ProductName = itm.ProductMaster.ProductName, Instructions = itm.Instructions, QtyBooked = itm.Qty, QtyBlocked = obj.QtyBlocked, QtyToDispatch = obj.QtyToDispatch, QtyDispatched = 0, QtyBal = itm.QtyBal, QtyAvailable = (int)itm.ProductMaster.ProductInventoryMasters.Sum(x => x.Qty), QtyInProduction = 0 });
                    //}

                    returnValue.data.Add(sdm);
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

        public IHttpActionResult GetOpenSalesOrderDispatchSummary()
        {
            SalesOrderDispatchSummaryResponse response = new SalesOrderDispatchSummaryResponse();

            try
            {
                var salesDetails = CommonFunctions.GetSalesDetailsFromSalesId();

                response.data = salesDetails
                    .GroupBy(x => x.SalesID)
                    .Select(g =>
                    {
                        var first = g.First();

                        var companyLocations = db.CompanyMasters
                        .Include(x => x.CompanyLocationMasters)
                        .Where(x => x.CompanyID == first.SalesMaster.CompanyLocationID)
                        .ToList()
                        .ToDictionary(x => x.CompanyID, x => x);

                        companyLocations.TryGetValue(first.SalesMaster.CompanyLocationID, out var companyLocation);

                        return new SalesOrderDispatchSummary
                        {
                            SalesID = first.SalesID,
                            SalesDate = first.SalesMaster.SalesDate,
                            CommittedDate = first.SalesMaster.CommittedDate,
                            SalesExecutive = first.SalesMaster.UserMaster?.Username ?? "",
                            CustomerName = companyLocation?.CompanyName ?? "",
                            LocationName = companyLocation?
                                .CompanyLocationMasters?
                                .FirstOrDefault(c => c.CompanyID == first.SalesMaster.CompanyLocationID)?
                                .LocationName ?? "",
                            ProductCount = g.Count(),
                            // Summary Totals
                            Qty = g.Sum(x => x.Qty),
                            QtyBlocked = g.Sum(x => x.QtyBlocked),
                            QtyRMBlocked = g.Sum(x => x.QtyRMBlocked),
                            QtyInProduction = g.Sum(x => x.QtyInProduction),
                            QtyProduced = g.Sum(x => x.QtyProduced),
                            QtyToDispatch = g.Sum(x => x.QtyToDispatch),
                            QtyDispatched = g.Sum(x => x.QtyDispatched),
                            QtyBal = g.Sum(x => x.QtyBal),
                            ProductDisplay = first?.ProductMaster.ProductName,
                            Products = g
                                .GroupBy(p => new
                                {
                                    p.ProductID,
                                    p.Package
                                })
                                .Select(p =>
                                {
                                    var prod = p.First();

                                    return new SalesOrderDispatchProduct
                                    {
                                        ProductID = prod.ProductID,
                                        ProductName = prod.ProductMaster?.ProductName ?? "",
                                        Packaging = prod.Package ?? "",
                                        Color = prod.ProductMaster?.Colour ?? "",
                                        Gms = prod.ProductMaster?.IncomingProductName ?? "",
                                        Quantity = p.Sum(x => x.Qty),
                                        ReadyQty = p.Sum(x => x.QtyToDispatch),
                                        QtyBlocked = p.Sum(x => x.QtyBlocked),
                                        QtyProduced = p.Sum(x => x.QtyProduced),
                                        QtyInProduction = p.Sum(x => x.QtyInProduction),
                                        QtyDispatched = p.Sum(x => x.QtyDispatched)
                                    };
                                })
                                .OrderBy(x => x.ProductName)
                                .ToList()
                        };
                    })
                    .ToList();

                response.Response.IsSuccessful();
            }
            catch (Exception ex)
            {
                response.Response.ResponseMsg = ex.Message;
                CommonLogger.Error(ex, ex.Message);
            }

            return Json(response);
        }

        [HttpGet]
        public IHttpActionResult GetDispatchedHistory(DateTime? fromDate = null, DateTime? toDate = null)
        {
            var returnValue = new SalesDispatchHistoryResponse();

            try
            {
                var dispatchDetailsQuery = db.SalesDispatchDetails
                    .Include(x => x.SalesDetail.SalesMaster.UserMaster)
                    .Include(x => x.SalesDetail.ProductMaster)
                    .AsQueryable();

                if (fromDate.HasValue)
                {
                    var from = fromDate.Value.Date;
                    dispatchDetailsQuery = dispatchDetailsQuery.Where(x => DbFunctions.TruncateTime(x.DispatchDate) >= from);
                }

                if (toDate.HasValue)
                {
                    var to = toDate.Value.Date;
                    dispatchDetailsQuery = dispatchDetailsQuery.Where(x => DbFunctions.TruncateTime(x.DispatchDate) <= to);
                }

                var dispatchDetails = dispatchDetailsQuery
                    .OrderByDescending(x => x.DispatchDate)
                    .ToList();

                var locationIds = dispatchDetails.Select(x => x.SalesDetail.SalesMaster.CompanyLocationID).Distinct().ToList();
                var companyLocations = db.CompanyLocationMasters
                    .Include(x => x.CompanyMaster)
                    .Where(x => locationIds.Contains(x.CompanyLocationID))
                    .ToList()
                    .ToDictionary(x => x.CompanyLocationID, x => x);
                var salesDetailIds = dispatchDetails.Select(x => x.SalesDetailsID).Distinct().ToList();
                var transporterDetailsMap = GetLatestTransporterDetailMap(salesDetailIds);
                var dispatchStatusMap = GetDispatchStatusDisplayMap(salesDetailIds);

                foreach (var dispatch in dispatchDetails)
                {
                    transporterDetailsMap.TryGetValue(dispatch.SalesDetailsID, out var transporterDetail);
                    companyLocations.TryGetValue(dispatch.SalesDetail.SalesMaster.CompanyLocationID, out var companyLocation);

                    returnValue.data.Add(new SalesDispatchHistoryItem
                    {
                        SalesDispatchID = dispatch.SalesDispatchID,
                        SalesID = dispatch.SalesDetail.SalesID,
                        SalesDetailsID = dispatch.SalesDetailsID,
                        SalesDate = dispatch.SalesDetail.SalesMaster.SalesDate,
                        CustomerName = companyLocation != null && companyLocation.CompanyMaster != null ? companyLocation.CompanyMaster.CompanyName : string.Empty,
                        LocationName = companyLocation != null ? companyLocation.LocationName : string.Empty,
                        ProductName = dispatch.SalesDetail.ProductMaster != null ? dispatch.SalesDetail.ProductMaster.ProductName : string.Empty,
                        Packaging = dispatch.SalesDetail.Package,
                        DispatchQty = dispatch.DispatchQty,
                        DispatchDate = transporterDetail != null && transporterDetail.DispatchDate.HasValue ? transporterDetail.DispatchDate : dispatch.DispatchDate,
                        DispatchStatus = dispatchStatusMap.ContainsKey(dispatch.SalesDetailsID) ? dispatchStatusMap[dispatch.SalesDetailsID] : string.Empty,
                        Transporter = transporterDetail != null ? transporterDetail.Transporter : string.Empty,
                        DocketNo = transporterDetail != null ? transporterDetail.DocketNo : string.Empty,
                        VehicleNo = transporterDetail != null ? transporterDetail.VehicleNo : string.Empty,
                        BillNo = transporterDetail != null ? transporterDetail.BillNo : string.Empty,
                        PackedBy = transporterDetail != null ? transporterDetail.PackedBy : string.Empty
                    });
                }

                returnValue.Response.IsSuccessful();
            }
            catch (Exception ex)
            {
                returnValue.Response.ResponseMsg = ex.Message;
                CommonLogger.Error(ex, ex.Message);
            }

            return Json(returnValue);
        }

        public IHttpActionResult SetNewDispatchBlockValues(Dictionary<string, int> parameters) //(int iSalesDetailsID, int iBlockedQty, int iToDispatchQty)
        {
            int iSalesDetailsID, iBlockedQty, iToDispatchQty, iToProduceQty, userId;
            iSalesDetailsID = iBlockedQty = iToDispatchQty = iToProduceQty = userId = 0;

            Int32.TryParse(parameters["iSalesDetailsID"].ToString(), out iSalesDetailsID);
            Int32.TryParse(parameters["iBlockedQty"].ToString(), out iBlockedQty);
            Int32.TryParse(parameters["iToDispatchQty"].ToString(), out iToDispatchQty);
            Int32.TryParse(parameters["iToProduceQty"].ToString(), out iToProduceQty);
            Int32.TryParse(parameters["UserID"].ToString(), out userId);

            var returnValue = new ResponseObj();

            try
            {
                using (var transaction = db.Database.BeginTransaction())
                {
                    var item = db.SalesDetails.SingleOrDefault(x => x.SalesDetailsID == iSalesDetailsID);
                    if (item == null)
                    {
                        returnValue.ResponseMsg = "Sales detail not found.";
                        return Json(returnValue);
                    }

                    item.QtyToDispatch = iToDispatchQty;
                    item.QtyBlocked = iBlockedQty;
                    db.Entry(item).State = System.Data.Entity.EntityState.Modified;

                    SyncPendingProductionProgram(item, iToProduceQty, userId);

                    db.SaveChanges();
                    transaction.Commit();
                }

                returnValue.IsSuccessful();

                //return GetAll();
            }
            catch (Exception ex)
            {
                //TODO error handling
                returnValue.ResponseMsg = ex.Message;
                CommonLogger.Error(ex, ex.Message);
            }

            return Json(returnValue);
        }

        public IHttpActionResult GetSalesDispatchDetailData(int salesId, int? salesDetailsId = null)
        {
            var response = new SalesDispatchTransporterDetailsResponse();

            try
            {
                //int detailId = salesDetailsId ?? 0;

                // Get latest transporter detail
                var transporterEntity = salesId > 0
                    ? db.SalesDispatchTransporterDetails
                        .AsNoTracking()
                        .Where(x => x.SalesID == salesId)
                        .OrderByDescending(x => x.DispatchDate)
                        .FirstOrDefault()
                    : null;

                response.transporterDetailsMasterObj = transporterEntity != null
                    ? mapper.Map<SalesDispatchTransporterDetailsMaster>(transporterEntity)
                    : new SalesDispatchTransporterDetailsMaster();

                // Get Sales Master with all required navigation properties
                var salesMaster = db.SalesMasters
                    .AsNoTracking()
                    .Include(x => x.UserMaster)
                    //.Include(x => x.CompanyMaster)
                    .FirstOrDefault(x => x.SalesID == salesId);

                if (salesMaster == null)
                {
                    response.responseObj.ResponseMsg = "Sales Order not found.";
                    return Json(response);
                }

                response.transporterDetailsMasterObj.SalesMasterObj =
                    mapper.Map<KPILib.Models.SalesMaster>(salesMaster);

                Company companyMaster = CommonFunctions.GetCompanyLocationById(response.transporterDetailsMasterObj.SalesMasterObj.CompanyLocationID);

                response.transporterDetailsMasterObj.SalesMasterObj.CompanyLocation =
                    companyMaster?.CompanyName + " " + "[" + companyMaster?.LocationName + "]" ?? string.Empty;

                // Get all sales details with product in one query
                var salesDetails = CommonFunctions.GetSalesDetailsFromSalesId(salesId);

                response.transporterDetailsMasterObj.SalesDetailListObj =
                    salesDetails.Select(sd => new SalesDetails
                    {
                        SalesDetailsID = sd.SalesDetailsID,
                        SalesID = sd.SalesID,
                        ProductID = sd.ProductID,
                        Qty = sd.Qty,
                        QtyBal = sd.QtyBal,
                        QtyBlocked = sd.QtyBlocked,
                        QtyRMBlocked = sd.QtyRMBlocked,
                        QtyInProduction = sd.QtyInProduction,
                        QtyProduced = sd.QtyProduced,
                        QtyToDispatch = sd.QtyToDispatch,
                        QtyDispatched = sd.QtyDispatched,
                        SalesStatusID = sd.SalesStatusID,
                        Color = sd.Color,
                        Gms = sd.Gms,
                        Package = sd.Package,
                        Rate = sd.Rate,
                        Instructions = sd.Instructions,
                        ProductName = sd.ProductMaster?.ProductName ?? string.Empty,
                        ReadyQty = GetReadyQty(sd),
                        SalesStatusName = Enum.GetName(typeof(enumSalesStatus), sd.SalesStatusID) ?? string.Empty,
                        GMSName = CommonFunctions.GetLookUpMasterDataFromLookupCode(sd.Gms)?.LookUpName ?? string.Empty
                    })
                    .ToList();

                //if (detailId > 0)
                //{
                //    var selected = response.transporterDetailsMasterObj.SalesDetailListObj
                //        .FirstOrDefault(x => x.SalesID == salesId);

                //    if (selected != null)
                //    {
                //        response.transporterDetailsMasterObj.DispatchQty =
                //            selected.QtyToDispatch > 0
                //                ? selected.QtyToDispatch
                //                : selected.ReadyQty;
                //    }
                //}

                response.responseObj.IsSuccessful();
            }
            catch (Exception ex)
            {
                response.responseObj.ResponseMsg = ex.Message;
                CommonLogger.Error(ex, ex.Message);
            }

            return Json(response);
        }

        [HttpPost]
        public IHttpActionResult SaveSalesDispatchDetailData(SalesDispatchTransporterDetailsMaster salesDispatchDetailMaster)
        {
            var returnValue = new SalesDispatchTransporterDetailsResponse();

            using (var transaction = db.Database.BeginTransaction())
            {
                try
                {
                    //if (salesDispatchDetailMaster.SalesDetailsID <= 0)
                    //{
                    //    throw new InvalidOperationException("Please select a product line to dispatch.");
                    //}

                    SalesDispatchTransporterDetail salesDispatchDetail = mapper.Map<SalesDispatchTransporterDetailsMaster, SalesDispatchTransporterDetail>(salesDispatchDetailMaster);

                    SalesDispatchTransporterDetail dispatchDetailObj = null;
                    // Try load existing by primary key
                    if (salesDispatchDetail.SDTRDId > 0)
                    {
                        dispatchDetailObj = db.SalesDispatchTransporterDetails.SingleOrDefault(x => x.SDTRDId == salesDispatchDetail.SDTRDId);
                    }
                    // Otherwise lookup by SalesDetailsID
                    else if (salesDispatchDetail.SalesID > 0)
                    {
                        dispatchDetailObj = db.SalesDispatchTransporterDetails.FirstOrDefault(x => x.SalesID == salesDispatchDetail.SalesID);
                    }

                    if (dispatchDetailObj != null)
                    {
                        ApplyUpdates(dispatchDetailObj, salesDispatchDetail);

                        dispatchDetailObj.UpdatedOn = DateTime.Now;
                        db.Entry(dispatchDetailObj).State = EntityState.Modified;
                    }
                    else
                    {
                        salesDispatchDetail.CreatedOn = DateTime.Now;
                        db.SalesDispatchTransporterDetails.Add(salesDispatchDetail);
                    }

                    if (salesDispatchDetailMaster.SalesDetailListObj != null && salesDispatchDetailMaster.SalesDetailListObj.Any())
                    {
                        salesDispatchDetailMaster.SalesDetailListObj.ForEach(sd =>
                        {
                            var salesDetail = db.SalesDetails.SingleOrDefault(x => x.SalesDetailsID == sd.SalesDetailsID);
                            if (salesDetail != null)
                            {
                                salesDetail.QtyToDispatch -= sd.QtyToDispatch;
                                salesDetail.QtyDispatched += sd.QtyToDispatch;
                                salesDetail.QtyBal = Math.Max(0, salesDetail.QtyBal - sd.QtyToDispatch);
                                salesDetail.SalesStatusID = salesDetail.QtyBal == 0 ? (int)enumSalesStatus.Completed_Closed : (salesDetail.QtyDispatched == 0 ? (int)enumSalesStatus.Dispatched : (int)enumSalesStatus.PartialInStock);
                                //salesDetail.QtyBlocked = sd.QtyBlocked;
                                db.Entry(salesDetail).State = EntityState.Modified;
                                //SyncPendingProductionProgram(salesDetail, sd.QtyToDispatch, salesDispatchDetail.UpdatedBy ?? salesDispatchDetail.CreatedBy ?? 0);
                            }
                        });
                        if (IsDispatchCompleted(salesDispatchDetail.DispatchStatus))
                        {
                            CompleteDispatch(salesDispatchDetail, salesDispatchDetailMaster.CreatedBy ?? salesDispatchDetailMaster.UpdatedBy ?? 0, salesDispatchDetailMaster.SalesDetailListObj);
                        }
                    }
                    db.SaveChanges();
                    transaction.Commit();
                    returnValue.responseObj.IsSuccessful();
                }
                catch (Exception ex)
                {
                    returnValue.responseObj.ResponseMsg = ex.Message;
                    CommonLogger.Error(ex, ex.Message);
                    transaction.Rollback();
                }
            }

            return Json(returnValue);
        }

        //private void SubmitSalesDispatchRacks(int salesDetailsId, List<int> rackIds, int userId)
        //{
        //    var existingRacks = db.SalesDispatchRacks.Where(x => x.SalesDetailsID == salesDetailsId).ToList();
        //    if (existingRacks.Count > 0)
        //    {
        //        db.SalesDispatchRacks.RemoveRange(existingRacks);
        //        db.SaveChanges();
        //    }
        //    if (rackIds != null && rackIds.Count > 0)
        //    {
        //        foreach (var rackId in rackIds)
        //        {
        //            db.SalesDispatchRacks.Add(new SalesDispatchRack
        //            {
        //                SalesDispatchID = salesDetailsId,
        //                RackID = rackId,
        //                UserID = userId,
        //                CreatedOn = DateTime.Now
        //            });
        //        }
        //        db.SaveChanges();
        //    }
        //}

        /// <summary>
        /// Assigns mapped fields without repeating code
        /// </summary>
        private void ApplyUpdates(SalesDispatchTransporterDetail target, SalesDispatchTransporterDetail source)
        {
            target.DispatchDate = source.DispatchDate;
            target.DispatchStatus = source.DispatchStatus;
            target.DocketNo = source.DocketNo;
            target.VehicleNo = source.VehicleNo;
            target.DocketPhotoPath = source.DocketPhotoPath;
            target.SmsSentFlag = source.SmsSentFlag;
            target.Transporter = source.Transporter;
            target.TransportationCharge = source.TransportationCharge;
            target.BillNo = source.BillNo;
            target.PackedBy = source.PackedBy;
            target.UpdatedBy = source.UpdatedBy;
            target.SalesID = source.SalesID;
        }

        private void CompleteDispatch(SalesDispatchTransporterDetail transporterDetail, int UserId, List<SalesDetails> salesDetails)
        {
            if (!transporterDetail.SalesID.HasValue || transporterDetail.SalesID.Value <= 0)
            {
                throw new InvalidOperationException("Sales detail is required to complete dispatch.");
            }

            //var salesDetail = db.SalesDetails
            //    .Include(x => x.SalesMaster.SalesDetails)
            //    .Include(x => x.ProductMaster.ProdReadyStoreds.Select(y => y.RackMaster))
            //    .FirstOrDefault(x => x.SalesID == transporterDetail.SalesID.Value);

            if (salesDetails == null)
            {
                throw new InvalidOperationException("Sales detail not found.");
            }

            //var dispatchQty = salesDetail.QtyToDispatch;
            //if (dispatchQty <= 0)
            //{
            //    throw new InvalidOperationException("No quantity is marked for dispatch for this sales order line.");
            //}

            //var availableStock = salesDetail.ProductMaster.ProdReadyStoreds.Where(x => x.Qty > 0).Sum(x => x.Qty);
            //if (availableStock < dispatchQty)
            //{
            //    throw new InvalidOperationException("Dispatch quantity cannot be completed because produced stock is not sufficient.");
            //}

            //var remainingQty = dispatchQty;
            var timestamp = transporterDetail.DispatchDate ?? DateTime.Now;
            //var stockEntries = salesDetail.ProductMaster.ProdReadyStoreds
            //    .Where(x => x.Qty > 0)
            //    .OrderBy(x => x.RcvdDate)
            //    .ThenBy(x => x.ProdReadyStoredID)
            //    .ToList();

            //foreach (var stockEntry in stockEntries)
            //{
            //    if (remainingQty <= 0)
            //    {
            //        break;
            //    }

            //    var qtyToConsume = Math.Min(stockEntry.Qty, remainingQty);
            //    stockEntry.Qty -= qtyToConsume;
            //    db.Entry(stockEntry).State = EntityState.Modified;
            //    remainingQty -= qtyToConsume;
            //}

            //if (remainingQty > 0)
            //{
            //    throw new InvalidOperationException("Unable to allocate the full dispatch quantity from ready stock.");
            //}
            salesDetails.ForEach(item =>
            {
                db.SalesDispatchDetails.Add(new SalesDispatchDetail
                {
                    SalesDetailsID = item.SalesDetailsID,
                    ProductID = item.ProductID,
                    DispatchQty = item.QtyToDispatch,
                    UserID = transporterDetail.UpdatedBy ?? transporterDetail.CreatedBy ?? UserId,
                    DispatchDate = timestamp,
                    DispatchNotes = GetDispatchStatusDisplay(item.SalesDetailsID)
                });

                RecalculateSalesStatuses(transporterDetail.SalesID ?? 0);
            });

            //salesDetail.QtyDispatched += dispatchQty;
            //salesDetail.QtyBal = Math.Max(0, salesDetail.QtyBal - dispatchQty);
            //salesDetail.QtyToDispatch -= dispatchQty;
            //db.Entry(salesDetail).State = EntityState.Modified;

            db.SaveChanges();
        }

        private void SyncPendingProductionProgram(SalesDetail item, int toProduceQty, int userId)
        {
            var pendingPrograms = db.ProductionPrograms
                .Where(x => x.SalesDetailsID == item.SalesDetailsID && x.ProductQtyCompleted == 0 && x.InProductionQty == 0)
                .OrderBy(x => x.ProductionProgramID)
                .ToList();

            if (toProduceQty <= 0)
            {
                RemovePendingPrograms(pendingPrograms);
                return;
            }

            if (item.ProductMaster == null)
            {
                throw new InvalidOperationException("Product not found for the selected sales order line.");
            }

            if (item.ProductMaster.MouldID <= 0)
            {
                throw new InvalidOperationException("No mould is configured for the selected product.");
            }

            var timestamp = DateTime.Now;
            var targetProgram = pendingPrograms.FirstOrDefault();
            if (targetProgram == null)
            {
                targetProgram = new ProductionProgram
                {
                    SalesDetailsID = item.SalesDetailsID,
                    ProductID = item.ProductID,
                    MouldID = item.ProductMaster.MouldID,
                    AddedOn = timestamp
                };
                db.ProductionPrograms.Add(targetProgram);
            }

            targetProgram.ProductQty = toProduceQty;
            targetProgram.MachineID = null;
            targetProgram.InProductionQty = 0;
            targetProgram.ProductQtyCompleted = 0;
            targetProgram.UserID = userId;
            targetProgram.LastModifiedOn = timestamp;

            db.SaveChanges();
            SyncProductionProgramMappings(targetProgram, item.ProductMaster, toProduceQty);

            if (pendingPrograms.Count > 1)
            {
                RemovePendingPrograms(pendingPrograms.Skip(1).ToList());
            }
        }

        private void SyncProductionProgramMappings(ProductionProgram program, ProductMaster product, int toProduceQty)
        {
            var existingMappings = db.ProductionProgramRMMappings
                .Where(x => x.ProductionProgramID == program.ProductionProgramID)
                .ToList();

            if (existingMappings.Count > 0)
            {
                db.ProductionProgramRMMappings.RemoveRange(existingMappings);
                db.SaveChanges();
            }

            var productRmMappings = db.ProductRawMaterialMappings
                .Where(x => x.ProductID == product.ProductID)
                .ToList();

            foreach (var productRm in productRmMappings)
            {
                db.ProductionProgramRMMappings.Add(new ProductionProgramRMMapping
                {
                    ProductID = productRm.ProductID,
                    RawMaterialID = productRm.RawMaterialID,
                    RMQty = CalculateRequiredRmQty(productRm.RMReqdForUOMQty, product.MinQtyUOM, toProduceQty),
                    ProductionProgramID = program.ProductionProgramID
                });
            }
        }

        private void RemovePendingPrograms(List<ProductionProgram> pendingPrograms)
        {
            if (pendingPrograms == null || pendingPrograms.Count == 0)
            {
                return;
            }

            var pendingProgramIds = pendingPrograms.Select(x => x.ProductionProgramID).ToList();
            var rmMappings = db.ProductionProgramRMMappings.Where(x => pendingProgramIds.Contains(x.ProductionProgramID)).ToList();
            if (rmMappings.Count > 0)
            {
                db.ProductionProgramRMMappings.RemoveRange(rmMappings);
            }

            db.ProductionPrograms.RemoveRange(pendingPrograms);
        }

        private int CalculateRequiredRmQty(decimal rmReqdForUomQty, decimal minQtyUom, int toProduceQty)
        {
            if (minQtyUom <= 0 || toProduceQty <= 0)
            {
                return 0;
            }

            return (int)Math.Ceiling(rmReqdForUomQty * (decimal)toProduceQty / minQtyUom);
        }

        private bool IsReadyToDispatchLine(SalesDetail salesDetail)
        {
            if (salesDetail == null || !salesDetail.IsActive || salesDetail.QtyBal <= 0)
            {
                return false;
            }

            return GetReadyQty(salesDetail) > 0;
        }

        private int GetReadyQty(SalesDetail salesDetail)
        {
            if (salesDetail == null)
            {
                return 0;
            }

            var lineReadyQty = Math.Max(0, salesDetail.QtyProduced - salesDetail.QtyDispatched);
            if (lineReadyQty == 0 || salesDetail.ProductMaster == null)
            {
                return lineReadyQty;
            }
            int qtyToDispatch = salesDetail.QtyToDispatch;
            if (qtyToDispatch == 0)
            {
                var availableProductStock = salesDetail.ProductMaster.ProdReadyStoreds != null
                    ? salesDetail.ProductMaster.ProdReadyStoreds.Where(x => x.Qty > 0).Sum(x => x.Qty)
                    : db.ProdReadyStoreds.Where(x => x.ProductID == salesDetail.ProductID && x.Qty > 0).Sum(x => x.Qty);

                var reservedForOtherLines = db.SalesDetails
                    .Where(x => x.IsActive
                        && x.ProductID == salesDetail.ProductID
                        && x.SalesDetailsID != salesDetail.SalesDetailsID)
                    .Select(x => (int?)x.QtyToDispatch)
                    .DefaultIfEmpty(0)
                    .Sum() ?? 0;

                var dispatchableQty = Math.Max(0, availableProductStock - reservedForOtherLines);
                qtyToDispatch = Math.Min(salesDetail.QtyBal, Math.Min(lineReadyQty, dispatchableQty));
            }
            return qtyToDispatch = qtyToDispatch == 0 ? lineReadyQty : qtyToDispatch;
        }

        private Dictionary<int, SalesDispatchTransporterDetail> GetLatestTransporterDetailMap(List<int> salesDetailIds)
        {
            if (salesDetailIds == null || salesDetailIds.Count == 0)
            {
                return new Dictionary<int, SalesDispatchTransporterDetail>();
            }

            List<int> listOfSalesId = GetSalesIdFromSalesDetailId(salesDetailIds);

            return db.SalesDispatchTransporterDetails
                .Where(x => x.SalesID.HasValue && listOfSalesId.Contains(x.SalesID.Value))
                .ToList()
                .GroupBy(x => x.SalesID.Value)
                .ToDictionary(
                    x => x.Key,
                    x => x.OrderByDescending(y => y.UpdatedOn ?? y.CreatedOn).FirstOrDefault());
        }

        private List<int> GetSalesIdFromSalesDetailId(List<int> salesDetailIds)
        {
            if (salesDetailIds == null || salesDetailIds.Count == 0)
            {
                return new List<int>();
            }
            return db.SalesDetails
                .Where(x => salesDetailIds.Contains(x.SalesDetailsID))
                .Select(x => x.SalesID)
                .Distinct()
                .ToList();
        }

        private Dictionary<int, string> GetDispatchStatusDisplayMap(List<int> salesDetailIds)
        {
            if (salesDetailIds == null || salesDetailIds.Count == 0)
            {
                return new Dictionary<int, string>();
            }

            List<int> listOfSalesId = GetSalesIdFromSalesDetailId(salesDetailIds);

            var latestStatusCodes = db.SalesDispatchTransporterDetails
                .Where(x => x.SalesID.HasValue
                    && listOfSalesId.Contains(x.SalesID.Value)
                    && x.DispatchStatus != null)
                .ToList()
                .GroupBy(x => x.SalesID.Value)
                .ToDictionary(
                    x => x.Key,
                    x => x.OrderByDescending(y => y.UpdatedOn ?? y.CreatedOn)
                        .Select(y => y.DispatchStatus)
                        .FirstOrDefault());

            var statusLookup = db.LookUpMasters
                .Where(x => x.LookUpType == ApplicationConstants.StatusType && x.IsActive)
                .ToList()
                .GroupBy(x => x.LookUpValue)
                .ToDictionary(x => x.Key, x => x.First().LookUpName);

            return latestStatusCodes.ToDictionary(
                x => x.Key,
                x => string.IsNullOrWhiteSpace(x.Value)
                    ? string.Empty
                    : (statusLookup.ContainsKey(x.Value) ? statusLookup[x.Value] : x.Value));
        }

        private string GetDispatchStatusDisplay(int salesDetailsId)
        {
            var dispatchStatusMap = GetDispatchStatusDisplayMap(new List<int> { salesDetailsId });
            return dispatchStatusMap.ContainsKey(salesDetailsId) ? dispatchStatusMap[salesDetailsId] : string.Empty;
        }

        private bool IsDispatchCompleted(string dispatchStatusCode)
        {
            if (string.IsNullOrWhiteSpace(dispatchStatusCode))
            {
                return false;
            }

            if (string.Equals(dispatchStatusCode, ApplicationStatus.Done, StringComparison.OrdinalIgnoreCase)
                || string.Equals(dispatchStatusCode.Trim(), "Done", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            var statusLookup = db.LookUpMasters
                .Where(x => x.LookUpType == ApplicationConstants.StatusType
                    && x.IsActive
                    && (x.LookUpValue == dispatchStatusCode || x.LookUpName == dispatchStatusCode))
                .Select(x => new { x.LookUpValue, x.LookUpName })
                .FirstOrDefault();

            return statusLookup != null
                && (string.Equals(statusLookup.LookUpValue, ApplicationStatus.Done, StringComparison.OrdinalIgnoreCase)
                    || string.Equals((statusLookup.LookUpName ?? string.Empty).Trim(), "Done", StringComparison.OrdinalIgnoreCase));
        }

        private void RecalculateSalesStatuses(int salesId = 0)
        {
            if (salesId == 0)
            {
                return;
            }

            SalesMaster salesMaster = db.SalesMasters
                                      .Include(x => x.SalesDetails)
                                      .FirstOrDefault(x => x.SalesID == salesId);

            foreach (var salesDetail in salesMaster.SalesDetails.Where(x => x.IsActive))
            {
                if (salesDetail.QtyBal <= 0)
                {
                    salesDetail.SalesStatusID = (int)enumSalesStatus.Dispatched;
                }
                else if (salesDetail.QtyInProduction > 0 || salesDetail.QtyProduced > 0 || salesDetail.QtyToDispatch > 0 || salesDetail.QtyDispatched > 0)
                {
                    salesDetail.SalesStatusID = (int)enumSalesStatus.In_Production;
                }
                else if (salesDetail.ProductionPrograms.Any(x => x.ProductQty > x.ProductQtyCompleted))
                {
                    salesDetail.SalesStatusID = (int)enumSalesStatus.Awaiting_Production;
                }
                else
                {
                    salesDetail.SalesStatusID = (int)enumSalesStatus.Procure_Material;
                }

                db.Entry(salesDetail).State = EntityState.Modified;
            }

            salesMaster.SalesStatusID = salesMaster.SalesDetails.Where(x => x.IsActive).All(x => x.QtyBal <= 0)
                ? (int)enumSalesStatus.Completed_Closed
                : salesMaster.SalesDetails.Where(x => x.IsActive).Max(x => x.SalesStatusID);

            db.Entry(salesMaster).State = EntityState.Modified;
        }
    }
}
