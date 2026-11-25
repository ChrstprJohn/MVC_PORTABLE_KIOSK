SET NOCOUNT ON;
SET XACT_ABORT ON;

IF DB_NAME() <> N'portable_kiosk_mvc_test_db'
    THROW 51000, 'Run this test on the MVC test database.', 1;

BEGIN TRANSACTION;

DECLARE @Now DATETIME2 = SYSUTCDATETIME();
DECLARE @ExpiredNumber NVARCHAR(20) = LEFT(REPLACE(CONVERT(NVARCHAR(36), NEWID()), N'-', N''), 19);
DECLARE @ValidNumber NVARCHAR(20) = @ExpiredNumber + N'V';

INSERT dbo.Orders (OrderNumber, OrderSource, OrderType, FulfillmentMethod, KitchenStatus, CreatedAt, ExpiresAt)
VALUES (@ExpiredNumber, N'KIOSK', N'DINE_IN', N'COUNTER_PICKUP', N'AWAITING_PAYMENT', DATEADD(MINUTE, -2, @Now), DATEADD(MINUTE, -1, @Now)),
       (@ValidNumber, N'KIOSK', N'DINE_IN', N'COUNTER_PICKUP', N'AWAITING_PAYMENT', @Now, DATEADD(MINUTE, 1, @Now));

INSERT dbo.Payments (OrderID, PaymentMethod, PaymentStatus, Amount)
SELECT OrderID, N'CASH_COUNTER', N'PENDING', 89.00
FROM dbo.Orders
WHERE OrderNumber IN (@ExpiredNumber, @ValidNumber);

EXEC dbo.Order_CancelExpiredPendingOrders @ExpiryMinutes = 30;

IF NOT EXISTS (
    SELECT 1 FROM dbo.Orders o JOIN dbo.Payments p ON p.OrderID = o.OrderID
    WHERE o.OrderNumber = @ExpiredNumber
      AND o.KitchenStatus = N'CANCELLED' AND p.PaymentStatus = N'EXPIRED'
)
    THROW 51001, 'An overdue cash order must expire and leave the kitchen queue.', 1;

IF NOT EXISTS (
    SELECT 1 FROM dbo.Orders o JOIN dbo.Payments p ON p.OrderID = o.OrderID
    WHERE o.OrderNumber = @ValidNumber
      AND o.KitchenStatus = N'AWAITING_PAYMENT' AND p.PaymentStatus = N'PENDING'
)
    THROW 51002, 'A cash order within its deadline must stay pending.', 1;

ROLLBACK TRANSACTION;

SELECT 'Cash order expiry and pending-order preservation passed.' AS Result;
