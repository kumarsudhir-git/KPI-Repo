$(function () {
    $.noConflict();

    showHideLoader();
    HideShowGMSInfoTextBox();
    IniTializeMultiSelect();
    InitializeDatePicker();
    InitializeDataTable();
    InitializeNumericsOnly();
    InitializeSelect2();
    InitializeMaterialDropdown();
})
function AddLineItemRowGeneric(url, methodType, selector, IsAppendData = true) {

    $.ajax({
        url: url,
        method: methodType,
        contentType: "application/json",
        success: function (data) {

            if (data != null) {
                if (IsAppendData) {
                    $(selector).append(data);
                }
                else {
                    $(selector).html(data);
                }
                $("form").removeData("validator");
                $("form").removeData("unobtrusiveValidation");
                $.validator.unobtrusive.parse("form");
            }
            else {
                alert("Server error");
                return false;
            }
        },
        error: function (result) {
            console.log(result);
            alert('Error occured');
            return false;
        }
    })
}
function LoadVendorDataGeneric(obj, dropdownId) {

    var $vendorData = $('#' + dropdownId);    // Cache the state dropdown

    // Clear the state dropdown
    $vendorData.empty();
    $vendorData.append('<option value="">--Select Company and Location--</option>'); // Add the default option

    var vendorId = $(obj).val();

    if (vendorId != null && vendorId != '' && vendorId != undefined) {

        $.ajax({
            url: '/Purchase/GetVendorWithLocationData',
            type: 'POST',
            data: { vendorType: vendorId },
            dataType: 'json',
            success: function (response) {
                // Loop through the response and populate the state dropdown
                $.each(response, function (index, elem) {
                    $vendorData.append($('<option>', {
                        value: elem.VendorId,
                        text: elem.VendorName
                    }));
                });
            },
            error: function (xhr, status, error) {
                console.error("Error fetching states: " + error);
            }
        });
    }
    else {
        return false;
    }

}
function DeleteLineItemRow(obj) {
    $(obj).closest('tr').remove();
}
function showHideLoader() {
    $(document).ajaxStart(function () {
        $("#loader").show(); // Show the loader
    }).ajaxStop(function () {
        $("#loader").hide(); // Hide the loader
    });
}
function HideShowGMSInfoTextBox(obj) {

    var GMSId = $(obj).val();

    if (GMSId != null && GMSId != "" && GMSId != undefined) {
        if (GMSId == "GSM002" || GMSId == "GSM003") {
            $('#GMSInfoTxtBoxDiv').show();
        }
        else {
            $('#GMSInfoTxtBoxDiv').hide();
        }
    }
}
function IniTializeMultiSelect() {
    $('.multiselectDropDown').selectpicker({
        includeSelectAllOption: false,  // Disable bootstrap-select's built-in Select All
        enableFiltering: true,
        buttonWidth: '100%',
        noneSelectedText: 'Select Multiple',
        selectedTextFormat: 'count > 4',
        countSelectedText: function (numSelected, numTotal) {
            if (numSelected === 0) {
                return 'Nothing selected';
            } else {
                return numSelected + ' of ' + numTotal + ' selected';
            }
        }
    });

    // Handle individual option selection
    $('.multiselectDropDown').on('changed.bs.select', function (e, clickedIndex, isSelected, previousValue) {
        // No special "Select All" logic needed now
    });

    // Refresh the selectpicker to update the UI
    $('.multiselectDropDown').selectpicker('refresh');
}
function InitializeDatePicker() {
    $('.datepicker').datepicker({
        dateFormat: 'dd-M-yy',  // Example format: 2024-10-12
        autoclose: true,
        todayHighlight: true
    });
}
function InitializeDataTable() {
    $('.AddDataTable').DataTable({
        "scrollCollapse": false,
        "paging": true,
        "select": false,
        //"orderBy": false,
        "order": []   // no initial ordering
    });
}
function InitializeNumericsOnly() {
    $('.AllowNumbersOnly').on('keypress', function (e) {

        // Check if the pressed key is a number
        if (e.which < 48 || e.which > 57) {
            e.preventDefault();
        }
        //var regex = new RegExp("^[a-zA-Z0-9]+$");
        //var key = String.fromCharCode(!event.charCode ? event.which : event.charCode);
        //if (!regex.test(key)) {
        //    event.preventDefault();
        //    return false;
        //}
    });
}
function InitializeSelect2() {
    $('.select2').select2({
        placeholder: function () {
            return $(this).data('placeholder');
        },
        allowClear: true,
        width: 'resolve'
    });
}
function CalculateAmountAndFinalAmount(obj) {
    var selectedGstOptions = $('#GST').find('option:selected');
    var $Quantity = parseFloat($('#Qty').val()) || 0;
    var $Discount = parseFloat($('#Discount').val()) || 0;
    var $Rate = parseFloat($('#Rate').val()) || 0;

    var $Amount = 0;
    var $FinalAmount = 0;

    if ($Quantity > 0 && $Rate > 0) {
        $Amount = $Quantity * $Rate;
        $('#Amount').val($Amount.toFixed(2));
    } else {
        $('#Amount').val("0.00");
    }

    var taxableAmount = Math.max(0, $Amount - $Discount);
    var gstPercentage = 0;
    selectedGstOptions.each(function () {
        var gstText = $(this).text() || "";
        var match = gstText.match(/-\s*([0-9]+(?:\.[0-9]+)?)\s*%?/);
        if (match && match.length > 1) {
            gstPercentage += parseFloat(match[1]) || 0;
        }
    });

    var gstAmount = (taxableAmount * gstPercentage) / 100;
    $FinalAmount = taxableAmount + gstAmount;
    $('#FinalAmount').val($FinalAmount.toFixed(2));
}
function ValidatePONumber(obj, PurchaseID) {
    var PONumber = $(obj).val();
    if (PONumber != null && PONumber != "" && PONumber != undefined) {
        $.ajax({
            url: '/Purchase/ValidatePONumber',
            type: 'POST',
            data: { poNumber: PONumber, purchaseID: PurchaseID},
            async: false,
            success: function (response) {
                if (response.Response.ResponseCode == 400) {
                    alert("PO Number already exists. Please enter a different PO Number.");
                    $(obj).val('');
                    isValid = false;
                } else {
                    isValid = true;
                }
            }
        });
    }
}

$(document).on('click', '.multiselectDropDown', function (e) {
    var $this = $(this);

    // Get the index of the clicked item
    var clickedIndex = $(e.target).index();

    // Check if the clicked item is the first item (Select All)
    var isSelectAll = clickedIndex === 0;

    // Get the "Select All" option
    var selectAllOption = $this.find('option').first();

    // Check if the current state is selected
    var isSelected = selectAllOption.is(':selected');

    // Deselect all options if "Select All" is clicked
    if (isSelectAll) {
        if (isSelected) {
            // Deselect all options
            $this.find('option').prop('selected', false);
            selectAllOption.prop('selected', true); // Reselect the "Select All" option
        } else {
            // Select all options
            // Select all options except the "Select All" itself
            $this.find('option').not(selectAllOption).prop('selected', true);
        }
    }
});
function setTooltip(select) {
    var text = $(select).find("option:selected").text();
    $(select).attr("title", text);
}
function InitializeMaterialDropdown() {
    
    // Existing dropdowns
    $(".material-dropdown").each(function () {
        setTooltip(this);
    });

    // Update tooltip when selection changes
    $(document).on("change", ".material-dropdown", function () {
        setTooltip(this);
    });
}