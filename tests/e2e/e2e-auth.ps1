# E2E trên API đang chạy (môi trường Development). Biến môi trường tuỳ chọn:
#   APPENG_API_URL     (mặc định http://localhost:5190)
#   APPENG_INVITE_CODE (mặc định mã mời dev 'appeng-dev-invite' — chỉ dùng cho máy dev)
$ErrorActionPreference = 'Stop'
$base = if ($env:APPENG_API_URL) { $env:APPENG_API_URL } else { 'http://localhost:5190' }
$invite = if ($env:APPENG_INVITE_CODE) { $env:APPENG_INVITE_CODE } else { 'appeng-dev-invite' }
$script:fail = 0

function Call($method, $path, $body = $null, $token = $null) {
    $headers = @{}
    if ($token) { $headers.Authorization = "Bearer $token" }
    $params = @{ Method = $method; Uri = "$base$path"; Headers = $headers; UseBasicParsing = $true }
    if ($null -ne $body) { $params.Body = ($body | ConvertTo-Json -Depth 5 -Compress); $params.ContentType = 'application/json; charset=utf-8' }
    try {
        $r = Invoke-WebRequest @params
        $json = if ($r.Content) { try { $r.Content | ConvertFrom-Json } catch { $r.Content } } else { $null }
        return @{ Status = [int]$r.StatusCode; Body = $json }
    } catch {
        $resp = $_.Exception.Response
        if (-not $resp) { throw }
        $text = (New-Object IO.StreamReader($resp.GetResponseStream())).ReadToEnd()
        return @{ Status = [int]$resp.StatusCode; Body = $text }
    }
}

function Check($name, $actual, $expected) {
    $ok = "$actual" -eq "$expected"
    if (-not $ok) { $script:fail++ }
    "{0} {1,-62} => {2}{3}" -f ($(if ($ok) { 'PASS' } else { 'FAIL' })), $name, $actual, $(if ($ok) { '' } else { "  (expected $expected)" })
}

function Decode-Jwt($jwt) {
    $p = $jwt.Split('.')[1].Replace('-', '+').Replace('_', '/')
    switch ($p.Length % 4) { 2 { $p += '==' } 3 { $p += '=' } }
    [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($p)) | ConvertFrom-Json
}

$stamp = Get-Date -Format 'HHmmssfff'
$learnerEmail = "learner$stamp@test.local"
$learnerPw = "Learner#Pass123"

"--- 1. Authentication basics"
Check 'GET /me without token -> 401' (Call GET '/api/Auth/me').Status 401
Check 'Login wrong password -> 401' (Call POST '/api/Auth/login' @{ email = 'administrator@localhost'; password = 'wrong-pass' }).Status 401
Check 'Login invalid body -> 400' (Call POST '/api/Auth/login' @{ email = 'not-an-email'; password = '' }).Status 400

$admin = (Call POST '/api/Auth/login' @{ email = 'administrator@localhost'; password = 'Administrator1!' }).Body
Check 'Admin login returns Bearer token' $admin.tokenType 'Bearer'
$claims = Decode-Jwt $admin.accessToken
Check 'JWT has iss/aud/sub/role' ("{0}|{1}|{2}|{3}" -f $claims.iss, $claims.aud, [bool]$claims.sub, $claims.role) "AppEng.Api|AppEng.App|True|Administrator"
Check 'JWT lifetime = 15 min' (($claims.exp - $claims.iat) / 60) 15
Check 'Tampered JWT -> 401' (Call GET '/api/Auth/me' -token ($admin.accessToken.Substring(0, $admin.accessToken.Length - 4) + 'AAAA')).Status 401

$me = (Call GET '/api/Auth/me' -token $admin.accessToken).Body
Check 'Admin /me isAdministrator' $me.isAdministrator 'True'
Check 'Admin /me has all 11 permissions' $me.permissions.Count 11

"--- 2. Register + default Learner role"
$reg = Call POST '/api/Auth/register' @{ email = $learnerEmail; password = $learnerPw; inviteCode = $invite }
Check 'Register -> 200' $reg.Status 200
$learner = $reg.Body
$lme = (Call GET '/api/Auth/me' -token $learner.accessToken).Body
Check 'Learner roles' ($lme.roles -join ',') 'Learner'
Check 'Learner permissions' ($lme.permissions -join ',') 'Vocabulary.View,Vocabulary.Create,Vocabulary.Update,Vocabulary.Delete,Language.Use'
Check 'Register duplicate email -> 400' (Call POST '/api/Auth/register' @{ email = $learnerEmail; password = $learnerPw; inviteCode = $invite }).Status 400
Check 'Register weak password -> 400' (Call POST '/api/Auth/register' @{ email = "weak$stamp@test.local"; password = 'abc'; inviteCode = $invite }).Status 400

"--- 3. Permission checks"
Check 'Learner GET /api/Roles -> 403' (Call GET '/api/Roles' -token $learner.accessToken).Status 403
Check 'Learner GET /api/Permissions -> 403' (Call GET '/api/Permissions' -token $learner.accessToken).Status 403
Check 'Learner GET /api/Users -> 403' (Call GET '/api/Users' -token $learner.accessToken).Status 403
$roles = (Call GET '/api/Roles' -token $admin.accessToken).Body
Check 'Admin GET /api/Roles -> has 3 system roles' ((@($roles | Where-Object { $_.name -in 'Administrator','ContentEditor','Learner' })).Count) 3
Check 'Admin GET /api/Permissions groups' ((Call GET '/api/Permissions' -token $admin.accessToken).Body.group -join ',') 'Users,Roles,Vocabulary,Language'
Check 'Create role with unknown permission -> 400' (Call POST '/api/Roles' @{ name = "Bad$stamp"; permissions = @('Foo.Bar') } $admin.accessToken).Status 400

"--- 4. Grant takes effect immediately (same access token)"
$userMgrRole = (Call POST '/api/Roles' @{ name = "UserManager$stamp"; permissions = @('Users.View', 'Users.ManageRoles', 'Roles.View') } $admin.accessToken)
Check 'Admin create role -> 201' $userMgrRole.Status 201
$roleId = $userMgrRole.Body
Check 'Assign role to learner -> 204' (Call PUT "/api/Users/$($lme.id)/roles" @{ roles = @('Learner', "UserManager$stamp") } $admin.accessToken).Status 204
Check 'Learner GET /api/Roles now -> 200 (no re-login)' (Call GET '/api/Roles' -token $learner.accessToken).Status 200

"--- 5. Privilege escalation is blocked"
Check 'Learner grants self Administrator -> 403' (Call PUT "/api/Users/$($lme.id)/roles" @{ roles = @('Learner', "UserManager$stamp", 'Administrator') } $learner.accessToken).Status 403
$creatorRole = "RoleCreator$stamp"; Call POST '/api/Roles' @{ name = $creatorRole; permissions = @('Roles.Create') } $admin.accessToken | Out-Null
Check 'Learner grants self role with perms not owned -> 403' (Call PUT "/api/Users/$($lme.id)/roles" @{ roles = @('Learner', "UserManager$stamp", $creatorRole) } $learner.accessToken).Status 403
Check 'Learner creates role (no Roles.Create) -> 403' (Call POST '/api/Roles' @{ name = "Evil$stamp"; permissions = @() } $learner.accessToken).Status 403
Check 'Learner removes admin role from admin -> 403' (Call PUT "/api/Users/$($me.id)/roles" @{ roles = @() } $learner.accessToken).Status 403

"--- 6. System role protection"
$adminRoleId = ($roles | Where-Object name -eq 'Administrator').id
$learnerRoleId = ($roles | Where-Object name -eq 'Learner').id
Check 'Update Administrator role -> 400' (Call PUT "/api/Roles/$adminRoleId" @{ name = 'Administrator'; permissions = @() } $admin.accessToken).Status 400
Check 'Delete Learner role -> 400' (Call DELETE "/api/Roles/$learnerRoleId" -token $admin.accessToken).Status 400
Check 'Remove last Administrator -> 400' (Call PUT "/api/Users/$($me.id)/roles" @{ roles = @('Learner') } $admin.accessToken).Status 400
Check 'Revoke role (delete) -> 204' (Call DELETE "/api/Roles/$roleId" -token $admin.accessToken).Status 204
Check 'Learner GET /api/Roles after revoke -> 403' (Call GET '/api/Roles' -token $learner.accessToken).Status 403

"--- 7. Refresh token rotation + reuse detection"
$r1 = $learner.refreshToken
$rot = Call POST '/api/Auth/refresh' @{ refreshToken = $r1 }
Check 'Refresh with R1 -> 200' $rot.Status 200
$r2 = $rot.Body.refreshToken
Check 'R2 differs from R1' ($r1 -ne $r2) 'True'
Check 'Reuse R1 -> 401 (reuse detected)' (Call POST '/api/Auth/refresh' @{ refreshToken = $r1 }).Status 401
Check 'R2 also revoked after reuse -> 401' (Call POST '/api/Auth/refresh' @{ refreshToken = $r2 }).Status 401
Check 'Garbage refresh token -> 401' (Call POST '/api/Auth/refresh' @{ refreshToken = 'garbage' }).Status 401

"--- 8. Logout / logout-all"
$s1 = (Call POST '/api/Auth/login' @{ email = $learnerEmail; password = $learnerPw }).Body
Check 'Logout -> 204' (Call POST '/api/Auth/logout' @{ refreshToken = $s1.refreshToken } $s1.accessToken).Status 204
Check 'Refresh after logout -> 401' (Call POST '/api/Auth/refresh' @{ refreshToken = $s1.refreshToken }).Status 401
$d1 = (Call POST '/api/Auth/login' @{ email = $learnerEmail; password = $learnerPw }).Body
$d2 = (Call POST '/api/Auth/login' @{ email = $learnerEmail; password = $learnerPw }).Body
Check 'Logout-all -> 204' (Call POST '/api/Auth/logout-all' -token $d1.accessToken).Status 204
Check 'Device 1 refresh after logout-all -> 401' (Call POST '/api/Auth/refresh' @{ refreshToken = $d1.refreshToken }).Status 401
Check 'Device 2 refresh after logout-all -> 401' (Call POST '/api/Auth/refresh' @{ refreshToken = $d2.refreshToken }).Status 401

"--- 9. Lockout after 5 wrong passwords"
1..5 | ForEach-Object { Call POST '/api/Auth/login' @{ email = $learnerEmail; password = 'wrong-password' } | Out-Null }
Check 'Correct password while locked -> 401' (Call POST '/api/Auth/login' @{ email = $learnerEmail; password = $learnerPw }).Status 401

"--- 10. Sample endpoint still protected"
Check 'Admin GET /api/Words -> 200' (Call GET '/api/Words' -token $admin.accessToken).Status 200

""
"FAILURES: $script:fail"
"LEARNER_PW=$learnerPw"
