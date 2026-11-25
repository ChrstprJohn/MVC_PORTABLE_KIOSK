# Run against the seeded MVC test database. This creates two real test orders.
param(
    [string]$BaseUrl = 'http://127.0.0.1:53219'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$BaseUrl = $BaseUrl.TrimEnd('/')
if (-not ([uri]$BaseUrl).IsLoopback) { throw 'Run this workflow against a local test database.' }
$session = [Microsoft.PowerShell.Commands.WebRequestSession]::new()

function Assert-Match($Page, [string]$Pattern, [string]$Message) {
    if ($Page.Content -notmatch $Pattern) { throw $Message }
}

function Get-KioskPage([string]$Path) {
    Invoke-WebRequest -Uri "$BaseUrl$Path" -WebSession $session
}

function Read-Token($Page) {
    $match = [regex]::Match($Page.Content, 'name="__RequestVerificationToken"[^>]+value="([^"]+)"')
    if (!$match.Success) { throw 'The kiosk page did not include an antiforgery token.' }
    return [Net.WebUtility]::HtmlDecode($match.Groups[1].Value)
}

function Invoke-KioskPost([string]$Path, $Page, [hashtable]$Fields = @{}) {
    $Fields['__RequestVerificationToken'] = Read-Token $Page
    Invoke-WebRequest -Uri "$BaseUrl$Path" -WebSession $session -Method Post -Body $Fields
}

function Read-Field($Page, [string]$Name) {
    $match = [regex]::Match($Page.Content, ('name="{0}"[^>]*?value="([^"]+)"' -f [regex]::Escape($Name)))
    if (!$match.Success) { throw "Missing kiosk form field '$Name'." }
    return [Net.WebUtility]::HtmlDecode($match.Groups[1].Value)
}

function Read-Link($Page, [string]$Pattern) {
    $match = [regex]::Match($Page.Content, $Pattern)
    if (!$match.Success) { throw "No catalog link was found for $Pattern. Install the catalog seed." }
    return [Net.WebUtility]::HtmlDecode($match.Groups[1].Value)
}

function Open-SeedProduct($Menu) {
    $categoryLink = Read-Link $Menu 'href="(/Kiosk/Menu\?categoryId=\d+)"'
    $category = Get-KioskPage $categoryLink
    $productLink = Read-Link $category 'href="(/Kiosk/Menu\?[^" ]*productId=\d+)" class="product-card-link'
    $product = Get-KioskPage $productLink
    Assert-Match $product 'Choose one size' 'Expected a product size selection.'
    $imageMatch = [regex]::Match($product.Content, '<img src="(/Content/images/[^\"]+)" class="variant-image')
    if ($imageMatch.Success) {
        $image = Get-KioskPage ([Net.WebUtility]::HtmlDecode($imageMatch.Groups[1].Value))
        if ($image.Headers['Content-Type'] -notmatch '^image/') { throw 'Variant image did not load.' }
    }
    return $product
}

function Add-SeedProduct($Product, [string]$Quantity) {
    $fields = @{
        productId = Read-Field $Product 'productId'
        categoryId = Read-Field $Product 'categoryId'
        variantId = Read-Field $Product 'variantId'
        quantity = $Quantity
    }
    return Invoke-KioskPost '/Kiosk/AddToCart' $Product $fields
}

function Read-OrderNumber($Page) {
    $match = [regex]::Match($Page.Content, 'class="complete-order-number">#([^<]+)<')
    if (!$match.Success) { throw 'No order number on the confirmation page.' }
    return [Net.WebUtility]::HtmlDecode($match.Groups[1].Value)
}

function Submit-TableNumberTwice($Page, [string]$TableNumber) {
    $handler = [Net.Http.HttpClientHandler]::new()
    $handler.CookieContainer = $session.Cookies
    $client = [Net.Http.HttpClient]::new($handler)
    $fields = [Collections.Generic.Dictionary[string, string]]::new()
    $fields.Add('__RequestVerificationToken', (Read-Token $Page))
    $fields.Add('tableNumber', $TableNumber)
    try {
        $requests = @(
            $client.PostAsync("$BaseUrl/Kiosk/TableNumber", [Net.Http.FormUrlEncodedContent]::new($fields))
            $client.PostAsync("$BaseUrl/Kiosk/TableNumber", [Net.Http.FormUrlEncodedContent]::new($fields))
        )
        $numbers = @()
        foreach ($request in $requests) {
            $response = $request.GetAwaiter().GetResult()
            try {
                $null = $response.EnsureSuccessStatusCode()
                $html = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
                $numbers += Read-OrderNumber @{ Content = $html }
            }
            finally { $response.Dispose() }
        }
        if ($numbers[0] -ne $numbers[1]) { throw 'Concurrent checkout submissions placed different orders.' }
        return $numbers[0]
    }
    finally { $client.Dispose() }
}

$welcome = Get-KioskPage '/'
Assert-Match $welcome 'Start order' 'Kiosk ordering is disabled or the welcome page is unavailable.'
Assert-Match (Get-KioskPage '/Kiosk/Cart') 'Start order' 'A fresh session could open the cart without starting an order.'
$missingToken = Invoke-WebRequest -Uri "$BaseUrl/Kiosk/Start" -Method Post -WebSession $session -SkipHttpErrorCheck
if ($missingToken.StatusCode -ne 400) { throw 'A POST without an antiforgery token was accepted.' }

$orderType = Invoke-KioskPost '/Kiosk/Start' $welcome
Assert-Match $orderType 'Dine-in' 'Order-type selection did not render.'
$menu = Invoke-KioskPost '/Kiosk/OrderType' $orderType @{ orderType = 'DINE_IN' }
Assert-Match $menu 'Customer menu' 'The menu did not render.'
$product = Open-SeedProduct $menu
$variant = Read-Field $product 'variantId'
$invalidQuantity = Add-SeedProduct $product '0'
Assert-Match $invalidQuantity 'Quantity must be between 1 and 99' 'The cart accepted a quantity of zero.'
$added = Add-SeedProduct $product '2'
Assert-Match $added 'was added successfully' 'No add-to-cart confirmation was shown.'

$cart = Get-KioskPage '/Kiosk/Cart'
Assert-Match $cart 'Total amount' 'The cart total did not render.'
$increase = Invoke-KioskPost '/Kiosk/UpdateCart' $cart @{ variantId = $variant; operation = 'increase' }
Assert-Match $increase 'select-none">\s*3\s*</span>' 'The cart did not increase the quantity.'
$decrease = Invoke-KioskPost '/Kiosk/UpdateCart' $increase @{ variantId = $variant; operation = 'decrease' }
Assert-Match $decrease 'select-none">\s*2\s*</span>' 'The cart did not decrease the quantity.'
$empty = Invoke-KioskPost '/Kiosk/UpdateCart' $decrease @{ variantId = $variant; operation = 'remove' }
Assert-Match $empty 'Your cart is empty' 'The cart did not remove the item.'
Assert-Match (Get-KioskPage '/Kiosk/Payment') 'Your cart is empty' 'Payment allowed an empty cart.'

$null = Add-SeedProduct $product '2'
$payment = Get-KioskPage '/Kiosk/Payment'
Assert-Match $payment 'Pay at the Counter' 'The cash payment option is unavailable.'
$fulfillment = Invoke-KioskPost '/Kiosk/Payment' $payment @{ paymentMethod = 'CASH_COUNTER' }
$locator = Invoke-KioskPost '/Kiosk/Fulfillment' $fulfillment @{ fulfillmentMethod = 'TABLE_SERVICE' }
Assert-Match $locator 'Enter your table locator number' 'Table service did not open the locator form.'
$invalidLocator = Invoke-KioskPost '/Kiosk/TableNumber' $locator @{ tableNumber = 'not digits' }
Assert-Match $invalidLocator 'Enter the number printed on your locator' 'The locator accepted a non-numeric number.'
$cashOrder = Submit-TableNumberTwice $locator '007'
$complete = Get-KioskPage '/Kiosk/Complete'
Assert-Match $complete 'Dine in / Table service' 'The confirmation lost the dine-in fulfillment selection.'
Assert-Match $complete 'go to the counter to pay' 'The confirmation is missing payment instructions.'
Assert-Match $complete 'id="completeExpiry"' 'A pending cash payment is missing the expiry countdown.'
$welcome = Invoke-KioskPost '/Kiosk/Finish' $complete
Assert-Match $welcome 'Start order' 'Done did not return to the welcome screen.'

$orderType = Invoke-KioskPost '/Kiosk/Start' $welcome
$menu = Invoke-KioskPost '/Kiosk/OrderType' $orderType @{ orderType = 'TAKEOUT' }
$null = Add-SeedProduct (Open-SeedProduct $menu) '1'
$payment = Get-KioskPage '/Kiosk/Payment'
Assert-Match (Get-KioskPage '/Kiosk/Fulfillment') 'Pay Online' 'Fulfillment allowed a missing payment selection.'
$online = Invoke-KioskPost '/Kiosk/Payment' $payment @{ paymentMethod = 'CASHLESS' }
Assert-Match $online 'Simulate Success' 'The simulated cashless payment did not render.'
$fulfillment = Invoke-KioskPost '/Kiosk/ConfirmOnlinePayment' $online
Assert-Match (Get-KioskPage '/Kiosk/Cart') 'Serve to My Table' 'A confirmed cashless payment allowed editing the cart.'
$complete = Invoke-KioskPost '/Kiosk/Fulfillment' $fulfillment @{ fulfillmentMethod = 'COUNTER_PICKUP' }
$cashlessOrder = Read-OrderNumber $complete
if ($cashlessOrder -eq $cashOrder) { throw 'The two checkout flows returned the same order number.' }
Assert-Match $complete 'Takeout / Counter pickup' 'The confirmation lost the takeout fulfillment selection.'
Assert-Match $complete 'wait while we prepare' 'The confirmation is missing cashless pickup instructions.'
if ($complete.Content -match 'id="completeExpiry"') { throw 'A paid cashless order displayed a pending-payment timer.' }

$welcome = Invoke-KioskPost '/Kiosk/Finish' $complete
$menu = Invoke-KioskPost '/Kiosk/OrderType' (Invoke-KioskPost '/Kiosk/Start' $welcome) @{ orderType = 'TAKEOUT' }
$welcome = Invoke-KioskPost '/Kiosk/Cancel' $menu
Assert-Match $welcome 'Start order' 'Cancel did not return to the welcome screen.'
Assert-Match (Get-KioskPage '/Kiosk/Menu') 'Start order' 'Cancel did not clear the active order.'

[pscustomobject]@{ CashOrder = $cashOrder; CashlessOrder = $cashlessOrder }
