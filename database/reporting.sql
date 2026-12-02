/*
    AssetDesk - reporting views and procedures for SQL Server 2016 SP1 or later.

    The application does not need these objects. They are for Power BI, Excel or
    ad-hoc queries against the AssetDesk database. Run after the schema exists:

        sqlcmd -S "(localdb)\MSSQLLocalDB" -d AssetDesk -i database/reporting.sql
*/

SET NOCOUNT ON;
GO

/* One row per asset with category, current holder and warranty state. */
CREATE OR ALTER VIEW dbo.vw_AssetRegister
AS
SELECT
    a.Id,
    a.AssetTag,
    a.Name,
    c.Name                      AS Category,
    a.Brand,
    a.Model,
    a.SerialNumber,
    a.Status,
    e.FullName                  AS AssignedTo,
    d.Name                      AS Department,
    a.Location,
    a.PurchaseDate,
    a.PurchaseCost,
    a.Supplier,
    a.WarrantyExpiry,
    CASE
        WHEN a.WarrantyExpiry IS NULL THEN N'Unknown'
        WHEN a.WarrantyExpiry < CAST(GETDATE() AS date) THEN N'Expired'
        WHEN a.WarrantyExpiry <= DATEADD(DAY, 60, CAST(GETDATE() AS date)) THEN N'Expiring'
        ELSE N'Active'
    END                         AS WarrantyState,
    DATEDIFF(MONTH, a.PurchaseDate, GETDATE()) AS AgeMonths
FROM dbo.Assets AS a
JOIN dbo.AssetCategories AS c ON c.Id = a.CategoryId
LEFT JOIN dbo.Employees AS e ON e.Id = a.AssignedEmployeeId
LEFT JOIN dbo.Departments AS d ON d.Id = e.DepartmentId;
GO

/* Ticket turnaround, for service-level reporting. */
CREATE OR ALTER VIEW dbo.vw_TicketTurnaround
AS
SELECT
    t.Id,
    t.Number,
    t.Title,
    t.Category,
    t.Priority,
    t.Status,
    a.AssetTag,
    emp.FullName                AS RequestedFor,
    tech.FullName               AS AssignedTo,
    t.CreatedAt,
    t.ResolvedAt,
    CAST(DATEDIFF(MINUTE, t.CreatedAt, COALESCE(t.ResolvedAt, SYSUTCDATETIME())) / 60.0 AS decimal(10, 1)) AS HoursOpen,
    CASE WHEN t.Status IN (N'Open', N'InProgress', N'OnHold') THEN 1 ELSE 0 END AS IsOpen
FROM dbo.Tickets AS t
LEFT JOIN dbo.Assets AS a ON a.Id = t.AssetId
LEFT JOIN dbo.Employees AS emp ON emp.Id = t.EmployeeId
LEFT JOIN dbo.AspNetUsers AS tech ON tech.Id = t.AssignedToId;
GO

/* Inventory value and counts per category (active assets only). */
CREATE OR ALTER PROCEDURE dbo.usp_InventorySummary
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        c.Name                                                      AS Category,
        COUNT(a.Id)                                                 AS Total,
        SUM(CASE WHEN a.Status IN (N'Assigned', N'Deployed') THEN 1 ELSE 0 END) AS InUse,
        SUM(CASE WHEN a.Status = N'InStock'  THEN 1 ELSE 0 END)     AS InStock,
        SUM(CASE WHEN a.Status = N'InRepair' THEN 1 ELSE 0 END)     AS InRepair,
        COALESCE(SUM(a.PurchaseCost), 0)                            AS ValueMvr
    FROM dbo.AssetCategories AS c
    LEFT JOIN dbo.Assets AS a ON a.CategoryId = c.Id AND a.Status <> N'Retired'
    GROUP BY c.Name
    ORDER BY ValueMvr DESC;
END;
GO

/* Assets whose warranty ends within @Days days (default 60). */
CREATE OR ALTER PROCEDURE dbo.usp_WarrantyExpiring
    @Days int = 60
AS
BEGIN
    SET NOCOUNT ON;

    SELECT AssetTag, Name, Category, Brand, Model, SerialNumber, AssignedTo, Location, WarrantyExpiry,
           DATEDIFF(DAY, CAST(GETDATE() AS date), WarrantyExpiry) AS DaysLeft
    FROM dbo.vw_AssetRegister
    WHERE Status <> N'Retired'
      AND WarrantyExpiry >= CAST(GETDATE() AS date)
      AND WarrantyExpiry <= DATEADD(DAY, @Days, CAST(GETDATE() AS date))
    ORDER BY WarrantyExpiry;
END;
GO

/* Monthly ticket volume and average resolution time for the last @Months months. */
CREATE OR ALTER PROCEDURE dbo.usp_TicketTrend
    @Months int = 6
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @From date = DATEADD(MONTH, -(@Months - 1), DATEFROMPARTS(YEAR(GETDATE()), MONTH(GETDATE()), 1));

    SELECT
        DATEFROMPARTS(YEAR(t.CreatedAt), MONTH(t.CreatedAt), 1)          AS [Month],
        COUNT(*)                                                         AS Opened,
        SUM(CASE WHEN t.ResolvedAt IS NOT NULL THEN 1 ELSE 0 END)        AS Resolved,
        CAST(AVG(CASE WHEN t.ResolvedAt IS NOT NULL
                      THEN DATEDIFF(MINUTE, t.CreatedAt, t.ResolvedAt) / 60.0 END) AS decimal(10, 1)) AS AvgHoursToResolve
    FROM dbo.Tickets AS t
    WHERE t.CreatedAt >= @From
    GROUP BY DATEFROMPARTS(YEAR(t.CreatedAt), MONTH(t.CreatedAt), 1)
    ORDER BY [Month];
END;
GO
