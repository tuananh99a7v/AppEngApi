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
    if ($null -ne $body) {
        $params.Body = [Text.Encoding]::UTF8.GetBytes(($body | ConvertTo-Json -Depth 6 -Compress))
        $params.ContentType = 'application/json; charset=utf-8'
    }
    try {
        $r = Invoke-WebRequest @params
        $text = [Text.Encoding]::UTF8.GetString($r.RawContentStream.ToArray())
        $json = if ($text) { try { $text | ConvertFrom-Json } catch { $text } } else { $null }
        return @{ Status = [int]$r.StatusCode; Body = $json }
    } catch {
        $resp = $_.Exception.Response
        if (-not $resp) { throw }
        $text = (New-Object IO.StreamReader($resp.GetResponseStream(), [Text.Encoding]::UTF8)).ReadToEnd()
        $json = try { $text | ConvertFrom-Json } catch { $text }
        return @{ Status = [int]$resp.StatusCode; Body = $json }
    }
}

function Check($name, $actual, $expected) {
    $ok = "$actual" -eq "$expected"
    if (-not $ok) { $script:fail++ }
    "{0} {1,-66} => {2}{3}" -f ($(if ($ok) { 'PASS' } else { 'FAIL' })), $name, $actual, $(if ($ok) { '' } else { "  (expected $expected)" })
}

$stamp = Get-Date -Format 'HHmmssfff'
$pw = 'Learner#Pass123'

"--- 1. Registration with invite code"
Check 'Register without invite code -> 400' (Call POST '/api/Auth/register' @{ email = "a$stamp@test.local"; password = $pw }).Status 400
Check 'Register with wrong invite code -> 400' (Call POST '/api/Auth/register' @{ email = "a$stamp@test.local"; password = $pw; inviteCode = 'nope' }).Status 400
$a = (Call POST '/api/Auth/register' @{ email = "a$stamp@test.local"; password = $pw; inviteCode = $invite }).Body
$b = (Call POST '/api/Auth/register' @{ email = "b$stamp@test.local"; password = $pw; inviteCode = $invite }).Body
Check 'Register A and B with invite code' ([bool]$a.accessToken -and [bool]$b.accessToken) 'True'
$ta = $a.accessToken; $tb = $b.accessToken
Check 'Learner permissions' ((Call GET '/api/Auth/me' -token $ta).Body.permissions -join ',') 'Vocabulary.View,Vocabulary.Create,Vocabulary.Update,Vocabulary.Delete,Language.Use'

"--- 2. Words CRUD + duplicates"
$res = Call POST '/api/Words' @{ term = 'resilient'; meaning = 'kiên cường, mau phục hồi'; partOfSpeech = 'adjective'; ipa = '/rɪˈzɪl.i.ənt/'; examples = @(@{ text = 'Children are very resilient.'; translation = 'Trẻ em rất kiên cường.' }); note = 'IELTS band 7'; tags = @('IELTS', 'Tính cách') } $ta
Check 'Create word -> 201' $res.Status 201
$w1 = $res.Body
Check 'Duplicate term + POS -> 409' (Call POST '/api/Words' @{ term = '  Resilient '; meaning = 'x'; partOfSpeech = 'adjective' } $ta).Status 409
Check 'Same term, other POS -> 201' (Call POST '/api/Words' @{ term = 'resilient'; meaning = 'người kiên cường'; partOfSpeech = 'noun' } $ta).Status 201
Check 'Invalid word (empty meaning) -> 400' (Call POST '/api/Words' @{ term = 'x'; meaning = '' } $ta).Status 400
$more = @(
    @{ term = 'apple'; meaning = 'quả táo'; partOfSpeech = 'noun'; tags = @('food') },
    @{ term = 'run'; meaning = 'chạy'; partOfSpeech = 'verb' },
    @{ term = 'beautiful'; meaning = 'đẹp'; partOfSpeech = 'adjective'; tags = @('IELTS') },
    @{ term = 'quickly'; meaning = 'nhanh chóng'; partOfSpeech = 'adverb' }
)
foreach ($w in $more) { Call POST '/api/Words' $w $ta | Out-Null }
$detail = (Call GET "/api/Words/$w1" -token $ta).Body
Check 'Get word detail (tags, example, status)' ("{0}|{1}|{2}|{3}" -f ($detail.tags -join ','), $detail.examples[0].translation, $detail.status, $detail.partOfSpeech) 'IELTS,Tính cách|Trẻ em rất kiên cường.|new|adjective'

"--- 3. Search / filter / paging"
Check 'Search without diacritics "kien cuong"' ((Call GET '/api/Words?search=kien%20cuong' -token $ta).Body.totalCount) 2
Check 'Search by English term "app"' ((Call GET '/api/Words?search=app' -token $ta).Body.items[0].term) 'apple'
Check 'Search special chars is safe ("%_")' ((Call GET '/api/Words?search=%25_' -token $ta).Body.totalCount) 0
Check 'Filter by tag (case-insensitive)' ((Call GET '/api/Words?tag=ielts' -token $ta).Body.totalCount) 2
Check 'Filter status=new' ((Call GET '/api/Words?status=new' -token $ta).Body.totalCount) 6
$page = (Call GET '/api/Words?page=2&pageSize=4&sort=term' -token $ta).Body
Check 'Paging page 2 of 4/page' ("{0}|{1}|{2}" -f $page.items.Count, $page.totalPages, $page.hasNextPage) '2|2|False'
Check 'Invalid pageSize -> 400' (Call GET '/api/Words?pageSize=500' -token $ta).Status 400

"--- 4. Data isolation between users"
Check 'B cannot read A word -> 404' (Call GET "/api/Words/$w1" -token $tb).Status 404
Check 'B list is empty' ((Call GET '/api/Words' -token $tb).Body.totalCount) 0
Check 'B cannot update A word -> 404' (Call PUT "/api/Words/$w1" @{ term = 'hacked'; meaning = 'x' } $tb).Status 404
Check 'B cannot delete A word -> 404' (Call DELETE "/api/Words/$w1" -token $tb).Status 404
Check 'B can add the same term (own store)' (Call POST '/api/Words' @{ term = 'resilient'; meaning = 'kiên cường'; partOfSpeech = 'adjective' } $tb).Status 201
Check 'B tags do not include A tags' ((Call GET '/api/Tags' -token $tb).Body.Count) 0

"--- 5. Update + tags"
Check 'Update word (replace tags) -> 204' (Call PUT "/api/Words/$w1" @{ term = 'resilient'; meaning = 'kiên cường'; partOfSpeech = 'adjective'; tags = @('IELTS', 'C1') } $ta).Status 204
$tags = (Call GET '/api/Tags' -token $ta).Body
Check 'Tag counts after update' (($tags | Sort-Object name | ForEach-Object { "$($_.name)=$($_.wordCount)" }) -join ',') 'C1=1,food=1,IELTS=2,Tính cách=0'
Check 'Create duplicate tag -> 409' (Call POST '/api/Tags' @{ name = 'ielts' } $ta).Status 409
Check 'Invalid tag color -> 400' (Call POST '/api/Tags' @{ name = 'x'; color = 'red' } $ta).Status 400

"--- 6. Settings"
Check 'Default settings' ((Call GET '/api/Settings' -token $ta).Body.timeZone) 'Asia/Ho_Chi_Minh'
Check 'Invalid time zone -> 400' (Call PUT '/api/Settings' @{ timeZone = 'Mars/Olympus'; dayStartHour = 4; newCardsPerDay = 3; maxReviewsPerDay = 200 } $ta).Status 400
Check 'Update settings (3 new/day)' ((Call PUT '/api/Settings' @{ timeZone = 'Asia/Ho_Chi_Minh'; dayStartHour = 4; newCardsPerDay = 3; maxReviewsPerDay = 200; reminderTime = '20:30:00' } $ta).Body.newCardsPerDay) 3

"--- 7. Review queue"
$q = (Call GET '/api/Reviews/queue?limit=10' -token $ta).Body
Check 'Queue respects new cards/day limit' ("{0}|{1}|{2}" -f $q.counts.new, $q.counts.due, $q.cards.Count) '3|0|3'
Check 'Queue card has next intervals (min)' ("{0}|{1}|{2}" -f $q.cards[0].nextIntervals.again, $q.cards[0].nextIntervals.good, $q.cards[0].nextIntervals.easy) '10|1440|5760'
$qc = (Call GET '/api/Reviews/queue?limit=10&mode=choice' -token $ta).Body
$c0 = $qc.cards[0]
Check 'Choice mode: 4 options incl. correct meaning' ("{0}|{1}" -f $c0.choices.Count, ($c0.choices -contains $c0.meaning)) '4|True'
Check 'Choice mode: no duplicated option' (($c0.choices | Select-Object -Unique).Count) 4

"--- 8. Submit reviews"
$card1 = $q.cards[0].cardId; $card2 = $q.cards[1].cardId
$rid = [guid]::NewGuid().ToString()
$r1 = Call POST '/api/Reviews' @{ clientReviewId = $rid; cardId = $card1; rating = 'good'; mode = 'flashcard'; durationMs = 4200 } $ta
Check 'Good on new card -> review, 1 day' ("{0}|{1}|{2}" -f $r1.Status, $r1.Body.status, $r1.Body.intervalDays) '200|review|1'
Check 'Counts after first review' ("{0}|{1}" -f $r1.Body.counts.new, $r1.Body.counts.reviewedToday) '2|1'
$r1b = Call POST '/api/Reviews' @{ clientReviewId = $rid; cardId = $card1; rating = 'again'; mode = 'flashcard' } $ta
Check 'Resend same clientReviewId -> same result, not re-graded' ("{0}|{1}|{2}" -f $r1b.Body.status, $r1b.Body.intervalDays, $r1b.Body.counts.reviewedToday) 'review|1|1'
Check 'Reuse clientReviewId for other card -> 409' (Call POST '/api/Reviews' @{ clientReviewId = $rid; cardId = $card2; rating = 'good' } $ta).Status 409
$r2 = Call POST '/api/Reviews' @{ clientReviewId = [guid]::NewGuid().ToString(); cardId = $card2; rating = 'again'; mode = 'typing'; answer = 'wrong' } $ta
Check 'Again on new card -> learning' ("{0}|{1}" -f $r2.Body.status, $r2.Body.intervalDays) 'learning|0'
Check 'Learning card is due again today' ((Call GET '/api/Reviews/queue?limit=10' -token $ta).Body.counts.due) 1
Check 'B cannot review A card -> 404' (Call POST '/api/Reviews' @{ clientReviewId = [guid]::NewGuid().ToString(); cardId = $card1; rating = 'good' } $tb).Status 404
Check 'Invalid rating -> 400' (Call POST '/api/Reviews' @{ clientReviewId = [guid]::NewGuid().ToString(); cardId = $card1; rating = 'perfect' } $ta).Status 400

"--- 9. Stats"
$s = (Call GET '/api/Stats/summary' -token $ta).Body
Check 'Summary counts' ("total={0} new={1} learning={2} review={3} mature={4}" -f $s.totalWords, $s.newWords, $s.learningWords, $s.reviewWords, $s.matureWords) 'total=6 new=4 learning=1 review=1 mature=0'
Check 'Summary today + streak' ("{0}|{1}|{2}|{3}" -f $s.reviewedToday, $s.studiedToday, $s.currentStreak, $s.longestStreak) '2|True|1|1'
$d = (Call GET '/api/Stats/daily' -token $ta).Body
$today = $d[-1]
Check 'Daily stats: 30 days, today numbers' ("{0}|{1}|{2}|{3}|{4}" -f $d.Count, $today.reviews, $today.correct, $today.newCardsStudied, $today.wordsAdded) '30|2|1|2|6'
Check 'B stats are separate' ((Call GET '/api/Stats/summary' -token $tb).Body.reviewedToday) 0

"--- 10. Reset / delete"
Check 'Reset progress -> 204' (Call POST "/api/Words/$((Call GET '/api/Words?search=apple' -token $ta).Body.items[0].id)/reset" -token $ta).Status 204
$tagC1 = ((Call GET '/api/Tags' -token $ta).Body | Where-Object name -eq 'C1').id
Check 'Delete tag -> 204, word kept' ("{0}|{1}" -f (Call DELETE "/api/Tags/$tagC1" -token $ta).Status, ((Call GET "/api/Words/$w1" -token $ta).Body.tags -join ',')) '204|IELTS'
Check 'Delete word -> 204' (Call DELETE "/api/Words/$w1" -token $ta).Status 204
Check 'Deleted word -> 404' (Call GET "/api/Words/$w1" -token $ta).Status 404

"--- 11. Admin sees only own vocabulary"
$admin = (Call POST '/api/Auth/login' @{ email = 'administrator@localhost'; password = 'Administrator1!' }).Body.accessToken
$learnerWord = (Call GET '/api/Words?search=apple' -token $ta).Body.items[0].id
Check 'Admin cannot open a learner''s word -> 404' (Call GET "/api/Words/$learnerWord" -token $admin).Status 404
Check 'Unauthenticated -> 401' (Call GET '/api/Words').Status 401

""
"FAILURES: $script:fail"
