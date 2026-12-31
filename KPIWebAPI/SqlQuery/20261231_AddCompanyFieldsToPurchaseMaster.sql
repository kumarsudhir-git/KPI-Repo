IF COL_LENGTH('dbo.PurchaseMaster', 'CompanyID') IS NULL
	ALTER TABLE dbo.PurchaseMaster ADD CompanyID INT NULL;

IF COL_LENGTH('dbo.PurchaseMaster', 'CompanyLocationMasterID') IS NULL
	ALTER TABLE dbo.PurchaseMaster ADD CompanyLocationMasterID INT NULL;
