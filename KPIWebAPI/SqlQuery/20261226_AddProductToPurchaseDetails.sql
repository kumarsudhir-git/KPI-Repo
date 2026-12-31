IF COL_LENGTH('dbo.PurchaseDetails', 'ProductID') IS NULL
BEGIN
	ALTER TABLE dbo.PurchaseDetails ADD ProductID int NULL;
END;
GO

IF EXISTS (
	SELECT 1
	FROM sys.columns
	WHERE object_id = OBJECT_ID('dbo.PurchaseDetails')
	  AND name = 'RawMatarialID'
	  AND is_nullable = 0
)
BEGIN
	ALTER TABLE dbo.PurchaseDetails ALTER COLUMN RawMatarialID int NULL;
END;
GO

IF NOT EXISTS (
	SELECT 1 FROM sys.foreign_keys
	WHERE name = 'FK_PurchaseDetails_ProductMaster'
	  AND parent_object_id = OBJECT_ID('dbo.PurchaseDetails')
)
BEGIN
	ALTER TABLE dbo.PurchaseDetails
		ADD CONSTRAINT FK_PurchaseDetails_ProductMaster
		FOREIGN KEY (ProductID) REFERENCES dbo.ProductMaster(ProductID);
END;
GO

IF NOT EXISTS (
	SELECT 1 FROM sys.check_constraints
	WHERE name = 'CK_PurchaseDetails_ExactlyOneItem'
	  AND parent_object_id = OBJECT_ID('dbo.PurchaseDetails')
)
BEGIN
	ALTER TABLE dbo.PurchaseDetails
		ADD CONSTRAINT CK_PurchaseDetails_ExactlyOneItem
		CHECK ((RawMatarialID IS NOT NULL AND ProductID IS NULL)
			OR (RawMatarialID IS NULL AND ProductID IS NOT NULL));
END;
GO
