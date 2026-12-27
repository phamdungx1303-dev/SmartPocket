# Run against a local SmartPocket demo instance with migrations already applied.
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidateRange(1, 65535)]
    [int]$Port,

    [Parameter(Mandatory)]
    [Security.SecureString]$Password
)

$ErrorActionPreference = 'Stop'
$baseUrl = "http://127.0.0.1:$Port"
$session = New-Object Microsoft.PowerShell.Commands.WebRequestSession
$userName = 'demo_' + [Guid]::NewGuid().ToString('N').Substring(0, 10)
$today = [DateTime]::Today

function Get-Page([string]$Path) {
    $response = Invoke-WebRequest -UseBasicParsing -Uri "$baseUrl$Path" -WebSession $session
    return $response.Content
}

function Send-Form([string]$Path, [string]$Page, [hashtable]$Fields) {
    $token = [regex]::Match($Page, 'name="__RequestVerificationToken"[^>]*value="([^"]+)"')
    if (!$token.Success) {
        throw "Missing antiforgery token for $Path."
    }

    $Fields['__RequestVerificationToken'] = [Net.WebUtility]::HtmlDecode($token.Groups[1].Value)
    $response = Invoke-WebRequest -UseBasicParsing -Uri "$baseUrl$Path" -WebSession $session -Method Post -Body $Fields
    if ($response.Content -match 'class="[^"]*field-validation-error|role="alert"[^>]*>[^<]+</div>') {
        throw "Form rejected at $Path. Check the demo instance and account in the browser."
    }
    return $response.Content
}

function Add-Category([string]$Name, [string]$Type) {
    $null = Send-Form '/Categories/Create' (Get-Page '/Categories') @{
        Name = $Name
        Type = $Type
        Icon = 'bi-cup-hot'
        Color = '#0B6B55'
    }
}

function Get-CategoryId([string]$Page, [string]$Name) {
    $option = [regex]::Match($Page, '<option value="(\d+)"[^>]*>' + [regex]::Escape($Name) + '</option>')
    if (!$option.Success) {
        throw "Demo category not found: $Name"
    }
    return $option.Groups[1].Value
}

function Add-Transaction([string]$Type, [string]$Category, [string]$Amount, [string]$Note) {
    $path = "/Transactions/Create$Type"
    $page = Get-Page $path
    $null = Send-Form $path $page @{
        CategoryId = Get-CategoryId $page $Category
        Amount = $Amount
        OccurredOn = $today.ToString('yyyy-MM-dd')
        Note = $Note
    }
}

$health = Get-Page '/health' | ConvertFrom-Json
if ($health.application -ne 'SmartPocket' -or $health.status -ne 'ok') {
    throw 'Start a local SmartPocket demo instance first.'
}

$plainPassword = [Net.NetworkCredential]::new('', $Password).Password
try {
    $profile = Send-Form '/Account/Register' (Get-Page '/Account/Register') @{
        UserName = $userName
        Password = $plainPassword
        ConfirmPassword = $plainPassword
    }
} finally {
    $plainPassword = $null
}
if (!$profile.Contains($userName)) {
    throw 'Demo registration failed.'
}
Write-Output "Demo account: $userName"

Add-Category 'Salary' 'Income'
Add-Category 'Food' 'Expense'
Add-Category 'Rent' 'Expense'
Add-Transaction 'Income' 'Salary' '1500000' 'Part-time salary'
Add-Transaction 'Expense' 'Food' '80000' 'Lunch, "campus"'
Add-Transaction 'Expense' 'Rent' '200000' 'Room'

$budgets = Get-Page "/Budgets?year=$($today.Year)&month=$($today.Month)"
$null = Send-Form '/Budgets/Save' $budgets @{
    CategoryId = Get-CategoryId $budgets 'Food'
    Year = $today.Year
    Month = $today.Month
    LimitAmount = '100000'
}

$goals = Send-Form '/SavingsGoals/Create' (Get-Page '/SavingsGoals') @{
    'Form.Name' = 'Laptop'
    'Form.TargetAmount' = '1000000'
    'Form.Deadline' = $today.AddYears(1).ToString('yyyy-MM-dd')
}
$goal = [regex]::Match($goals, 'name="Deposit.SavingsGoalId" value="(\d+)"')
$key = [regex]::Match($goals, 'name="Deposit.RequestKey" value="([^"]+)"')
if (!$goal.Success -or !$key.Success) {
    throw 'The demo goal was not created.'
}
$null = Send-Form '/SavingsGoals/Deposit' $goals @{
    'Deposit.SavingsGoalId' = $goal.Groups[1].Value
    'Deposit.RequestKey' = $key.Groups[1].Value
    'Deposit.Amount' = '500000'
}
Write-Output 'Demo data created. Sign in with the account above to see the monthly history and goals.'
