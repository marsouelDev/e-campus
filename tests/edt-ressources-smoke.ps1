# Tests API complets : emploi du temps, creneaux, regles de gestion, ressources
# CDC e-Academie : RG-04 -> RG-12, ET-01 -> ET-05, RP-01 -> RP-06, RG-09, RG-10
# Prerequis : backend lance sur http://localhost:5232 (base de donnees existante)
#
# NB : dans e-merge, les ecritures emploi du temps (creneaux, publication,
# ajustement responsable, traitement d'indisponibilite) sont reservees au role
# "ResponsableAcademique" — l'Admin n'y a PAS acces ([Authorize(Roles=Responsable)]).
# Le script cree donc un compte responsable de test.

$ErrorActionPreference = "Continue"
$Base = "http://localhost:5232"
$script:pass = 0
$script:fail = 0
$script:echecs = @()

function Check($nom, $cond, $detail = "") {
    if ($cond) { $script:pass++; Write-Host "  [OK]   $nom" -ForegroundColor Green }
    else {
        $script:fail++
        $script:echecs += "$nom $detail"
        Write-Host "  [FAIL] $nom  $detail" -ForegroundColor Red
    }
}

function Invoke-Api($method, $url, $body = $null, $token = $null, $contentType = "application/json") {
    $h = @{}
    if ($token) { $h["Authorization"] = "Bearer $token" }
    try {
        if ($null -eq $body) {
            $r = Invoke-WebRequest -Method $method -Uri $url -Headers $h -UseBasicParsing -TimeoutSec 30
        }
        else {
            $json = if ($body -is [string]) { $body } else { $body | ConvertTo-Json -Depth 6 -Compress }
            $r = Invoke-WebRequest -Method $method -Uri $url -Headers $h -ContentType $contentType -Body $json -UseBasicParsing -TimeoutSec 30
        }
        $data = $null
        try { $data = $r.Content | ConvertFrom-Json } catch { }
        return @{ status = [int]$r.StatusCode; data = $data; raw = $r.Content }
    }
    catch {
        $resp = $_.Exception.Response
        if ($resp) {
            $status = [int]$resp.StatusCode
            $txt = ""
            try {
                $stream = $resp.GetResponseStream()
                $reader = New-Object System.IO.StreamReader($stream)
                $txt = $reader.ReadToEnd()
                $reader.Close()
            } catch { }
            $data = $null
            try { $data = $txt | ConvertFrom-Json } catch { }
            return @{ status = $status; data = $data; raw = $txt }
        }
        return @{ status = 0; data = $null; raw = $_.Exception.Message }
    }
}

function Msg($res) {
    if ($res.data -and $res.data.message) { return $res.data.message }
    return $res.raw
}

function New-Ressource([string]$token, [string[]]$fichiers) {
    # $fichiers = champs curl -F (Titre/Type/Lien/Fichier...)
    $dir = Join-Path $env:TEMP "ecampus-tests"
    New-Item -ItemType Directory -Force -Path $dir | Out-Null
    $out = Join-Path $dir ("out-{0}.json" -f [guid]::NewGuid().ToString("N"))
    $curlArgs = @("-s", "-o", $out, "-w", "%{http_code}", "-X", "POST",
              "$Base/api/v1/enseignements/1/ressources", "-H", "Authorization: Bearer $token") + $fichiers
    $code = & curl.exe @curlArgs 2>$null
    $data = $null
    if (Test-Path $out) { try { $data = Get-Content $out -Raw | ConvertFrom-Json } catch { } ; Remove-Item $out -Force -ErrorAction SilentlyContinue }
    return @{ code = "$code"; data = $data }
}

# ---------- Logins ----------
Write-Host "=== AUTHENTIFICATION ===" -ForegroundColor Cyan
$rAdmin = Invoke-Api POST "$Base/api/auth/login" @{ email = "admin@gmail.com"; password = "Admin2026Pass" }
$rEns1  = Invoke-Api POST "$Base/api/auth/login" @{ email = "ens1.test@ecampus.test"; password = "ecampus2026" }
$rEns2  = Invoke-Api POST "$Base/api/auth/login" @{ email = "ens2.test@ecampus.test"; password = "ecampus2026" }
$rEtu   = Invoke-Api POST "$Base/api/auth/login" @{ email = "etudiant.test@ecampus.test"; password = "ecampus2026" }

Check "Login admin" ($rAdmin.status -eq 200 -and $rAdmin.data.token)
Check "Login enseignant 1 (affecte ens 1,2,7)" ($rEns1.status -eq 200 -and $rEns1.data.token)
Check "Login enseignant 2" ($rEns2.status -eq 200 -and $rEns2.data.token)
Check "Login etudiant (classe 1)" ($rEtu.status -eq 200 -and $rEtu.data.token)

$T  = $rAdmin.data.token
$TE1 = $rEns1.data.token
$TE2 = $rEns2.data.token
$TT  = $rEtu.data.token
if (-not $T) { Write-Host "Abandon : pas de jeton admin." -ForegroundColor Red; exit 1 }

# ---------- Compte responsable de test (mutations EDT) ----------
$respEmail = "resp.test@ecampus.test"
$users = Invoke-Api GET "$Base/api/users/all?role=ResponsableAcademique" $null $T
$respUser = $null
if ($users.data) { $respUser = $users.data | Where-Object { $_.email -eq $respEmail } | Select-Object -First 1 }
if (-not $respUser) {
    $created = Invoke-Api POST "$Base/api/users/create" @{
        email = $respEmail; fullName = "Responsable Test"; role = "ResponsableAcademique"
    } $T
    Check "Creation compte ResponsableAcademique de test" (($created.status -eq 200) -or ($created.status -eq 201)) "status=$($created.status) msg=$(Msg $created)"
}
$rResp = Invoke-Api POST "$Base/api/auth/login" @{ email = $respEmail; password = "ecampus2026" }
Check "Login responsable academique" ($rResp.status -eq 200 -and $rResp.data.token) "status=$($rResp.status)"
$TR = $rResp.data.token
if (-not $TR) { Write-Host "Abandon : pas de jeton responsable." -ForegroundColor Red; exit 1 }

# ---------- GET emploi du temps (ET-01, CO-02) ----------
Write-Host "`n=== CONSULTATION EMPLOI DU TEMPS ===" -ForegroundColor Cyan
$all = Invoke-Api GET "$Base/api/v1/emplois-du-temps" $null $T
Check "GET /emplois-du-temps -> 200" ($all.status -eq 200)
Check "Au moins 5 creneaux en base" ($all.data -and @($all.data).Count -ge 5) "recus: $(@($all.data).Count)"

$fClasse = Invoke-Api GET "$Base/api/v1/emplois-du-temps?classe=1" $null $T
Check "Filtre classe=1 -> 200 et tous en classe 1" ($fClasse.status -eq 200 -and (@($fClasse.data) | Where-Object { $_.classeId -ne 1 }).Count -eq 0)

$fJour = Invoke-Api GET "$Base/api/v1/emplois-du-temps?jour=Mardi" $null $T
Check "Filtre jour=Mardi -> 200 et tous Mardi" ($fJour.status -eq 200 -and (@($fJour.data) | Where-Object { $_.jour -ne "Mardi" }).Count -eq 0)

$fSalle = Invoke-Api GET "$Base/api/v1/emplois-du-temps?salle=1" $null $T
Check "Filtre salle=1 -> 200 et tous en salle A101" ($fSalle.status -eq 200 -and (@($fSalle.data) | Where-Object { $_.salleId -ne 1 }).Count -eq 0)

$fEns = Invoke-Api GET "$Base/api/v1/emplois-du-temps?enseignant=5" $null $T
Check "Filtre enseignant=5 -> 200 et non vide" ($fEns.status -eq 200 -and @($fEns.data).Count -ge 1)

$one = Invoke-Api GET "$Base/api/v1/emplois-du-temps/1" $null $T
Check "GET /emplois-du-temps/1 -> 200" ($one.status -eq 200)
$missing = Invoke-Api GET "$Base/api/v1/emplois-du-temps/999999" $null $T
Check "GET creneau inexistant -> 404" ($missing.status -eq 404)

$noAuth = Invoke-Api GET "$Base/api/v1/emplois-du-temps"
Check "GET sans jeton -> 401" ($noAuth.status -eq 401)
$etuGet = Invoke-Api GET "$Base/api/v1/emplois-du-temps" $null $TT
Check "GET comme etudiant (lecture) -> 200" ($etuGet.status -eq 200)

# ---------- Validations a la creation ----------
Write-Host "`n=== CREATION DE CRENEAUX : VALIDATIONS ===" -ForegroundColor Cyan
$baseBody = @{ enseignementId = 4; jour = "Lundi"; heureDebut = "14:00:00"; heureFin = "16:00:00"; salleId = $null }

$ok = Invoke-Api POST "$Base/api/v1/emplois-du-temps" $baseBody $TR
Check "Creneau valide (ens 4, Lundi 14-16) -> 200 Brouillon" ($ok.status -eq 200 -and $ok.data.statut -eq "Brouillon") "status=$($ok.status) statut=$($ok.data.statut) msg=$(Msg $ok)"
$idCreneau = if ($ok.data) { $ok.data.id } else { 0 }

$badJour = Invoke-Api POST "$Base/api/v1/emplois-du-temps" @{ enseignementId = 4; jour = "Dimanche"; heureDebut = "14:00:00"; heureFin = "16:00:00"; salleId = $null } $TR
Check "Jour invalide -> 400" ($badJour.status -eq 400) "status=$($badJour.status) msg=$(Msg $badJour)"

$badHeure = Invoke-Api POST "$Base/api/v1/emplois-du-temps" @{ enseignementId = 4; jour = "Lundi"; heureDebut = "16:00:00"; heureFin = "16:00:00"; salleId = $null } $TR
Check "Heure fin <= debut -> 400" ($badHeure.status -eq 400) "status=$($badHeure.status)"

$badEns = Invoke-Api POST "$Base/api/v1/emplois-du-temps" @{ enseignementId = 999999; jour = "Lundi"; heureDebut = "14:00:00"; heureFin = "16:00:00"; salleId = $null } $TR
Check "Enseignement introuvable -> 404" ($badEns.status -eq 404) "status=$($badEns.status)"

$badSalle = Invoke-Api POST "$Base/api/v1/emplois-du-temps" @{ enseignementId = 4; jour = "Lundi"; heureDebut = "14:00:00"; heureFin = "16:00:00"; salleId = 999999 } $TR
Check "Salle introuvable -> 400" ($badSalle.status -eq 400) "status=$($badSalle.status)"

# ---------- RG-04 a RG-07 : conflits ----------
Write-Host "`n=== REGLES DE GESTION : CONFLITS ===" -ForegroundColor Cyan
# RG-06 : classe 1 a deja Lundi 10-12 (creneau 1)
$rg06 = Invoke-Api POST "$Base/api/v1/emplois-du-temps" @{ enseignementId = 4; jour = "Lundi"; heureDebut = "11:00:00"; heureFin = "12:00:00"; salleId = $null } $TR
Check "RG-06 conflit classe -> 409" ($rg06.status -eq 409) "status=$($rg06.status) msg=$(Msg $rg06)"
Check "RG-06 message contient 'Conflit classe'" ((Msg $rg06) -match "Conflit classe")

# RG-05 : salle A101 deja occupee Mardi 08-10 (creneau 3)
$rg05s = Invoke-Api POST "$Base/api/v1/emplois-du-temps" @{ enseignementId = 6; jour = "Mardi"; heureDebut = "08:00:00"; heureFin = "09:00:00"; salleId = 1 } $TR
Check "RG-05 conflit salle -> 409" ($rg05s.status -eq 409) "status=$($rg05s.status) msg=$(Msg $rg05s)"
Check "RG-05 message contient 'Conflit salle'" ((Msg $rg05s) -match "Conflit salle")

# RG-05 : salle TINY (2 places) vs effectif 3 (classe 1)
$rg05c = Invoke-Api POST "$Base/api/v1/emplois-du-temps" @{ enseignementId = 4; jour = "Lundi"; heureDebut = "17:00:00"; heureFin = "18:00:00"; salleId = 2 } $TR
Check "RG-05 capacite insuffisante -> 409" ($rg05c.status -eq 409) "status=$($rg05c.status) msg=$(Msg $rg05c)"
Check "RG-05 message contient 'Capacit'" ((Msg $rg05c) -match "Capacit")

# RG-04 : ens 1 (user 5) deja pris Mardi 10-12 sur l'enseignement 7
$rg04 = Invoke-Api POST "$Base/api/v1/emplois-du-temps" @{ enseignementId = 1; jour = "Mardi"; heureDebut = "11:00:00"; heureFin = "12:00:00"; salleId = $null } $TR
Check "RG-04 conflit enseignant -> 409" ($rg04.status -eq 409) "status=$($rg04.status) msg=$(Msg $rg04)"
Check "RG-04 message contient 'Conflit enseignant'" ((Msg $rg04) -match "Conflit enseignant")

# RG-07 : ens 7 volume 4h deja entierement planifie (creneaux 4 et 5)
$rg07 = Invoke-Api POST "$Base/api/v1/emplois-du-temps" @{ enseignementId = 7; jour = "Mardi"; heureDebut = "14:00:00"; heureFin = "15:00:00"; salleId = $null } $TR
Check "RG-07 volume depasse -> 409" ($rg07.status -eq 409) "status=$($rg07.status) msg=$(Msg $rg07)"
Check "RG-07 message contient 'Volume'" ((Msg $rg07) -match "Volume")

# ---------- RBAC creation / modification / suppression ----------
Write-Host "`n=== RBAC EMPLOI DU TEMPS ===" -ForegroundColor Cyan
# e-merge : les ecritures EDT sont reservees a ResponsableAcademique
$admPost = Invoke-Api POST "$Base/api/v1/emplois-du-temps" @{ enseignementId = 4; jour = "Samedi"; heureDebut = "08:00:00"; heureFin = "10:00:00"; salleId = $null } $T
Check "POST creneau comme admin -> 403 (comportement e-merge)" ($admPost.status -eq 403) "status=$($admPost.status)"
$ensPost = Invoke-Api POST "$Base/api/v1/emplois-du-temps" @{ enseignementId = 4; jour = "Samedi"; heureDebut = "08:00:00"; heureFin = "10:00:00"; salleId = $null } $TE1
Check "POST creneau comme enseignant -> 403" ($ensPost.status -eq 403) "status=$($ensPost.status)"
$etuPost = Invoke-Api POST "$Base/api/v1/emplois-du-temps" @{ enseignementId = 4; jour = "Samedi"; heureDebut = "08:00:00"; heureFin = "10:00:00"; salleId = $null } $TT
Check "POST creneau comme etudiant -> 403" ($etuPost.status -eq 403) "status=$($etuPost.status)"
$ensPut = Invoke-Api PUT "$Base/api/v1/emplois-du-temps/$idCreneau" $baseBody $TE1
Check "PUT creneau comme enseignant -> 403" ($ensPut.status -eq 403) "status=$($ensPut.status)"
$ensDel = Invoke-Api DELETE "$Base/api/v1/emplois-du-temps/$idCreneau" $null $TE1
Check "DELETE creneau comme enseignant -> 403" ($ensDel.status -eq 403) "status=$($ensDel.status)"
$noAuthPost = Invoke-Api POST "$Base/api/v1/emplois-du-temps" $baseBody
Check "POST creneau sans jeton -> 401" ($noAuthPost.status -eq 401) "status=$($noAuthPost.status)"

# ---------- Modification / suppression ----------
Write-Host "`n=== MODIFICATION ET SUPPRESSION ===" -ForegroundColor Cyan
$upd = Invoke-Api PUT "$Base/api/v1/emplois-du-temps/$idCreneau" @{ enseignementId = 4; jour = "Lundi"; heureDebut = "16:00:00"; heureFin = "18:00:00"; salleId = $null } $TR
Check "PUT creneau valide -> 200" ($upd.status -eq 200) "status=$($upd.status) msg=$(Msg $upd)"
Check "PUT applique la nouvelle heure" ($upd.data.heureDebut -eq "16:00:00") "debut=$($upd.data.heureDebut)"

$updBad = Invoke-Api PUT "$Base/api/v1/emplois-du-temps/$idCreneau" @{ enseignementId = 4; jour = "Lundi"; heureDebut = "18:00:00"; heureFin = "17:00:00"; salleId = $null } $TR
Check "PUT heure fin <= debut -> 400" ($updBad.status -eq 400) "status=$($updBad.status)"

$updJour = Invoke-Api PUT "$Base/api/v1/emplois-du-temps/$idCreneau" @{ enseignementId = 4; jour = "Funday"; heureDebut = "16:00:00"; heureFin = "18:00:00"; salleId = $null } $TR
Check "PUT jour invalide -> 400" ($updJour.status -eq 400) "status=$($updJour.status)"

$updEns = Invoke-Api PUT "$Base/api/v1/emplois-du-temps/$idCreneau" @{ enseignementId = 5; jour = "Lundi"; heureDebut = "16:00:00"; heureFin = "18:00:00"; salleId = $null } $TR
Check "PUT changement d'enseignement refuse -> 400" ($updEns.status -eq 400) "status=$($updEns.status)"

$del = Invoke-Api DELETE "$Base/api/v1/emplois-du-temps/$idCreneau" $null $TR
Check "DELETE creneau brouillon -> 204" ($del.status -eq 204) "status=$($del.status)"

$delPublie = Invoke-Api DELETE "$Base/api/v1/emplois-du-temps/1" $null $TR
Check "DELETE creneau publie refuse -> 400" ($delPublie.status -eq 400) "status=$($delPublie.status) msg=$(Msg $delPublie)"

$delMissing = Invoke-Api DELETE "$Base/api/v1/emplois-du-temps/999999" $null $TR
Check "DELETE creneau inexistant -> 404" ($delMissing.status -eq 404) "status=$($delMissing.status)"

# ---------- RG-10 : annee cloturee lecture seule ----------
Write-Host "`n=== RG-10 ANNEE CLOTUREE ===" -ForegroundColor Cyan
# Creneau de test sur l'annee 3 (enseignement 4), tant que l'annee est en brouillon
$clotInit = Invoke-Api POST "$Base/api/v1/emplois-du-temps" @{ enseignementId = 4; jour = "Samedi"; heureDebut = "10:00:00"; heureFin = "12:00:00"; salleId = $null } $TR
Check "Creneau de test sur annee 3 (brouillon) -> 200" ($clotInit.status -eq 200) "status=$($clotInit.status) msg=$(Msg $clotInit)"
$idClot = if ($clotInit.data) { $clotInit.data.id } else { 0 }

docker exec e-campus-db-1 mysql -uroot -pecampus_root_pwd -D ecampus -e "UPDATE AnneesAcademiques SET Statut='Cloturee' WHERE Id=3;" 2>$null | Out-Null
$clot = Invoke-Api POST "$Base/api/v1/emplois-du-temps" @{ enseignementId = 4; jour = "Samedi"; heureDebut = "14:00:00"; heureFin = "16:00:00"; salleId = $null } $TR
Check "RG-10 creneau sur annee cloturee -> 400" ($clot.status -eq 400) "status=$($clot.status) msg=$(Msg $clot)"
Check "RG-10 message 'lecture seule'" ((Msg $clot) -match "lecture seule")

$clotPut = Invoke-Api PUT "$Base/api/v1/emplois-du-temps/$idClot" @{ enseignementId = 4; jour = "Samedi"; heureDebut = "14:00:00"; heureFin = "16:00:00"; salleId = $null } $TR
Check "RG-10 modification sur annee cloturee -> 400" ($clotPut.status -eq 400) "status=$($clotPut.status) msg=$(Msg $clotPut)"

$clotDel = Invoke-Api DELETE "$Base/api/v1/emplois-du-temps/$idClot" $null $TR
Check "RG-10 suppression sur annee cloturee -> 400" ($clotDel.status -eq 400) "status=$($clotDel.status)"

docker exec e-campus-db-1 mysql -uroot -pecampus_root_pwd -D ecampus -e "UPDATE AnneesAcademiques SET Statut='Brouillon' WHERE Id=3;" 2>$null | Out-Null
$restore = Invoke-Api PUT "$Base/api/v1/emplois-du-temps/$idClot" @{ enseignementId = 4; jour = "Samedi"; heureDebut = "14:00:00"; heureFin = "16:00:00"; salleId = $null } $TR
Check "Apres restoration, modification possible -> 200" ($restore.status -eq 200) "status=$($restore.status) msg=$(Msg $restore)"

# ---------- ET-03 : publication / depublication ----------
Write-Host "`n=== ET-03 PUBLICATION ===" -ForegroundColor Cyan
$pub = Invoke-Api POST "$Base/api/v1/emplois-du-temps/publier?classe=2&annee=1" $null $TR
Check "Publier classe 2 (2 brouillons) -> 200 publies=2" ($pub.status -eq 200 -and $pub.data.publies -eq 2) "status=$($pub.status) publies=$($pub.data.publies) msg=$(Msg $pub)"

$pub2 = Invoke-Api POST "$Base/api/v1/emplois-du-temps/publier?classe=2&annee=1" $null $TR
Check "Deuxieme publication -> deja publie" ($pub2.status -eq 200 -and ((Msg $pub2) -match "d.j.*publi")) "msg=$(Msg $pub2)"

$pubVide = Invoke-Api POST "$Base/api/v1/emplois-du-temps/publier?classe=999&annee=1" $null $TR
Check "Publier classe inexistante -> 400" ($pubVide.status -eq 400) "status=$($pubVide.status)"

$pubEns = Invoke-Api POST "$Base/api/v1/emplois-du-temps/publier?classe=1&annee=1" $null $TE1
Check "Publier comme enseignant -> 403" ($pubEns.status -eq 403) "status=$($pubEns.status)"
$pubAdm = Invoke-Api POST "$Base/api/v1/emplois-du-temps/publier?classe=1&annee=1" $null $T
Check "Publier comme admin -> 403 (comportement e-merge)" ($pubAdm.status -eq 403) "status=$($pubAdm.status)"
$pubEtu = Invoke-Api POST "$Base/api/v1/emplois-du-temps/publier?classe=1&annee=1" $null $TT
Check "Publier comme etudiant -> 403" ($pubEtu.status -eq 403) "status=$($pubEtu.status)"

$creneauxClasse2 = Invoke-Api GET "$Base/api/v1/emplois-du-temps?classe=2" $null $T
Check "Creneaux classe 2 passes a Publie" ((@($creneauxClasse2.data) | Where-Object { $_.statut -ne "Publie" }).Count -eq 0)

$depub = Invoke-Api POST "$Base/api/v1/emplois-du-temps/depublier?classe=2&annee=1" $null $TR
Check "Depublier classe 2 -> 200 depublies=2" ($depub.status -eq 200 -and $depub.data.depublies -eq 2) "status=$($depub.status) depublies=$($depub.data.depublies)"

$depub2 = Invoke-Api POST "$Base/api/v1/emplois-du-temps/depublier?classe=2&annee=1" $null $TR
Check "Depublier sans publie -> 400" ($depub2.status -eq 400) "status=$($depub2.status)"

# ---------- RG-08 : modification d'un publie = ajustement trace ----------
Write-Host "`n=== RG-08 AJUSTEMENTS TRACES ===" -ForegroundColor Cyan
$modifPublie = Invoke-Api PUT "$Base/api/v1/emplois-du-temps/1" @{ enseignementId = 1; jour = "Lundi"; heureDebut = "10:30:00"; heureFin = "12:00:00"; salleId = 1 } $TR
Check "PUT creneau publie -> 200" ($modifPublie.status -eq 200) "status=$($modifPublie.status) msg=$(Msg $modifPublie)"

$ajApres = Invoke-Api GET "$Base/api/v1/emplois-du-temps/ajustements?classe=1" $null $T
$nbApres = @($ajApres.data).Count
Check "RG-08 ajustement cree automatiquement (GET /ajustements non vide)" ($ajApres.status -eq 200 -and $nbApres -ge 1) "status=$($ajApres.status) nb=$nbApres"
$modifTrace = $ajApres.data | Where-Object { $_.creneauId -eq 1 -and $_.type -eq "Modification" } | Select-Object -First 1
Check "RG-08 trace type=Modification sur creneau 1" ($null -ne $modifTrace)

$modifRetour = Invoke-Api PUT "$Base/api/v1/emplois-du-temps/1" @{ enseignementId = 1; jour = "Lundi"; heureDebut = "10:00:00"; heureFin = "12:00:00"; salleId = 1 } $TR
Check "Remise en place creneau publie -> 200" ($modifRetour.status -eq 200) "status=$($modifRetour.status)"

# ---------- ET-05 : ajustements (report, remplacement, changement de salle) ----------
Write-Host "`n=== ET-05 AJUSTEMENTS ===" -ForegroundColor Cyan
$ajType = Invoke-Api POST "$Base/api/v1/emplois-du-temps/4/ajuster" @{ type = "Invalide"; motif = "test" } $TR
Check "Type d'ajustement invalide -> 400" ($ajType.status -eq 400) "status=$($ajType.status) msg=$(Msg $ajType)"

$ajMotif = Invoke-Api POST "$Base/api/v1/emplois-du-temps/4/ajuster" @{ type = "Report"; motif = "  " } $TR
Check "Ajustement sans motif -> 400 (RG-08)" ($ajMotif.status -eq 400) "status=$($ajMotif.status)"

$ajOk = Invoke-Api POST "$Base/api/v1/emplois-du-temps/4/ajuster" @{
    type = "Report"; motif = "Conge medical"
    nouveauJour = "Mardi"; nouvelleHeureDebut = "14:00:00"; nouvelleHeureFin = "16:00:00"
} $TR
Check "Report valide -> 200 avec ancien/nouvel etat" ($ajOk.status -eq 200 -and $ajOk.data.ancienEtat -and $ajOk.data.nouvelEtat) "status=$($ajOk.status) msg=$(Msg $ajOk)"

# Conflit a l'ajustement : creneau 5 vers Mardi 14:30-15:30 = chevauche creneau 4 devenu 14-16
$ajConflit = Invoke-Api POST "$Base/api/v1/emplois-du-temps/5/ajuster" @{
    type = "Report"; motif = "test conflit"
    nouveauJour = "Mardi"; nouvelleHeureDebut = "14:30:00"; nouvelleHeureFin = "15:30:00"
} $TR
Check "Ajustement en conflit -> 409" ($ajConflit.status -eq 409) "status=$($ajConflit.status) msg=$(Msg $ajConflit)"

$ajJour = Invoke-Api POST "$Base/api/v1/emplois-du-temps/4/ajuster" @{ type = "Report"; motif = "test jour"; nouveauJour = "Funday" } $TR
Check "Ajustement jour invalide -> 400" ($ajJour.status -eq 400) "status=$($ajJour.status)"

$ajRg12 = Invoke-Api POST "$Base/api/v1/emplois-du-temps/4/ajuster" @{ type = "Remplacement"; motif = "test RG-12" } $TR
Check "RG-12 remplacement sans remplacant -> 400" ($ajRg12.status -eq 400) "status=$($ajRg12.status) msg=$(Msg $ajRg12)"
Check "RG-12 message mentionne RG-12" ((Msg $ajRg12) -match "RG-12")

$ajRempl = Invoke-Api POST "$Base/api/v1/emplois-du-temps/4/ajuster" @{ type = "Remplacement"; motif = "Remplacement test"; nouvelEnseignantId = 6 } $TR
Check "RG-12 remplacement designe -> 200" ($ajRempl.status -eq 200) "status=$($ajRempl.status) msg=$(Msg $ajRempl)"

# Nettoyage : retrait de l'affectation Remplacant creee sur l'enseignement 7
$affects = Invoke-Api GET "$Base/api/v1/enseignements/7/affectations" $null $T
if ($affects.data) {
    foreach ($a in $affects.data) {
        if ($a.enseignantId -eq 6 -and $a.role -eq "Remplacant") {
            $null = Invoke-Api DELETE "$Base/api/v1/enseignements/affectations/$($a.id)" $null $TR
        }
    }
}

$ajEtu = Invoke-Api POST "$Base/api/v1/emplois-du-temps/4/ajuster" @{ type = "Report"; motif = "test"; nouveauJour = "Jeudi" } $TT
Check "Ajustement comme etudiant -> 403" ($ajEtu.status -eq 403) "status=$($ajEtu.status)"
$ajAdm = Invoke-Api POST "$Base/api/v1/emplois-du-temps/4/ajuster" @{ type = "Report"; motif = "test"; nouveauJour = "Jeudi" } $T
Check "Ajustement comme admin -> 403 (comportement e-merge)" ($ajAdm.status -eq 403) "status=$($ajAdm.status)"

$ajEnsOk = Invoke-Api POST "$Base/api/v1/emplois-du-temps/4/ajuster" @{
    type = "Report"; motif = "Ajustement enseignant"
    nouveauJour = "Mardi"; nouvelleHeureDebut = "14:00:00"; nouvelleHeureFin = "16:00:00"
} $TE1
Check "Ajustement comme enseignant -> 200" ($ajEnsOk.status -eq 200) "status=$($ajEnsOk.status) msg=$(Msg $ajEnsOk)"

# ---------- ET-04 : indisponibilites ----------
Write-Host "`n=== ET-04 INDISPONIBILITES ===" -ForegroundColor Cyan
$indOk = Invoke-Api POST "$Base/api/v1/indisponibilites" @{ enseignantId = 5; dateDebut = "2027-01-04"; dateFin = "2027-01-11"; motif = "Conge medical" } $TR
Check "Creation indispo par responsable -> 200" ($indOk.status -eq 200) "status=$($indOk.status) msg=$(Msg $indOk)"
$idInd = if ($indOk.data) { $indOk.data.id } else { 0 }

$indDates = Invoke-Api POST "$Base/api/v1/indisponibilites" @{ enseignantId = 5; dateDebut = "2027-01-11"; dateFin = "2027-01-04"; motif = "test" } $TR
Check "Date fin < debut -> 400" ($indDates.status -eq 400) "status=$($indDates.status)"

$indMotif = Invoke-Api POST "$Base/api/v1/indisponibilites" @{ enseignantId = 5; dateDebut = "2027-01-04"; dateFin = "2027-01-05"; motif = " " } $TR
Check "Motif requis -> 400" ($indMotif.status -eq 400) "status=$($indMotif.status)"

$indInconnu = Invoke-Api POST "$Base/api/v1/indisponibilites" @{ enseignantId = 999999; dateDebut = "2027-01-04"; dateFin = "2027-01-05"; motif = "test" } $TR
Check "Enseignant inexistant -> 400" ($indInconnu.status -eq 400) "status=$($indInconnu.status)"

$indAutre = Invoke-Api POST "$Base/api/v1/indisponibilites" @{ enseignantId = 6; dateDebut = "2027-01-04"; dateFin = "2027-01-05"; motif = "test" } $TE1
Check "Enseignant signale l'indispo d'un autre -> 403" ($indAutre.status -eq 403) "status=$($indAutre.status)"

$indEtu = Invoke-Api POST "$Base/api/v1/indisponibilites" @{ enseignantId = 5; dateDebut = "2027-01-04"; dateFin = "2027-01-05"; motif = "test" } $TT
Check "Creation indispo comme etudiant -> 403" ($indEtu.status -eq 403) "status=$($indEtu.status)"

$indAdm = Invoke-Api POST "$Base/api/v1/indisponibilites" @{ enseignantId = 5; dateDebut = "2027-01-04"; dateFin = "2027-01-05"; motif = "test" } $T
Check "Creation indispo comme admin -> 403 (comportement e-merge)" ($indAdm.status -eq 403) "status=$($indAdm.status)"

$indListe = Invoke-Api GET "$Base/api/v1/indisponibilites" $null $T
Check "GET indisponibilites -> 200" ($indListe.status -eq 200 -and @($indListe.data).Count -ge 1)

$indListeEns = Invoke-Api GET "$Base/api/v1/indisponibilites?enseignant=5&statut=EnAttente" $null $T
Check "Filtres enseignant/statut -> 200" ($indListeEns.status -eq 200) "status=$($indListeEns.status)"

$indEnsOk = Invoke-Api POST "$Base/api/v1/indisponibilites" @{ enseignantId = 5; dateDebut = "2027-01-04"; dateFin = "2027-01-11"; motif = "Voyage" } $TE1
Check "Enseignant cree sa propre indispo -> 200" ($indEnsOk.status -eq 200) "status=$($indEnsOk.status) msg=$(Msg $indEnsOk)"

$indCreneaux = Invoke-Api GET "$Base/api/v1/indisponibilites/$idInd/creneaux" $null $T
Check "Creneaux impactes -> 200 et non vide" ($indCreneaux.status -eq 200 -and @($indCreneaux.data).Count -ge 1) "nb=$(@($indCreneaux.data).Count)"
$indMissing = Invoke-Api GET "$Base/api/v1/indisponibilites/999999/creneaux" $null $T
Check "Creneaux impactes indispo inexistante -> 404" ($indMissing.status -eq 404) "status=$($indMissing.status)"

$trEtu = Invoke-Api POST "$Base/api/v1/indisponibilites/$idInd/traiter" $null $TT
Check "Traiter comme etudiant -> 403" ($trEtu.status -eq 403) "status=$($trEtu.status)"
$trEns = Invoke-Api POST "$Base/api/v1/indisponibilites/$idInd/traiter" $null $TE1
Check "Traiter comme enseignant -> 403" ($trEns.status -eq 403) "status=$($trEns.status)"
$trAdm = Invoke-Api POST "$Base/api/v1/indisponibilites/$idInd/traiter" $null $T
Check "Traiter comme admin -> 403 (comportement e-merge)" ($trAdm.status -eq 403) "status=$($trAdm.status)"

$trOk = Invoke-Api POST "$Base/api/v1/indisponibilites/$idInd/traiter" $null $TR
Check "Traiter comme responsable -> 200 statut Traitee" ($trOk.status -eq 200 -and $trOk.data.statut -eq "Traitee") "status=$($trOk.status)"
$trDeux = Invoke-Api POST "$Base/api/v1/indisponibilites/$idInd/traiter" $null $TR
Check "Deuxieme traitement -> 400" ($trDeux.status -eq 400) "status=$($trDeux.status) msg=$(Msg $trDeux)"

# ---------- RP-01 a RP-06 : ressources pedagogiques ----------
Write-Host "`n=== RESSOURCES PEDAGOGIQUES (RP-01 -> RP-06, RG-09) ===" -ForegroundColor Cyan
$ressListe = Invoke-Api GET "$Base/api/v1/enseignements/1/ressources" $null $T
Check "GET ressources enseignement 1 -> 200" ($ressListe.status -eq 200) "status=$($ressListe.status)"

# Fichier de test
$dir = Join-Path $env:TEMP "ecampus-tests"
New-Item -ItemType Directory -Force -Path $dir | Out-Null
$pdf = Join-Path $dir "cours-test.pdf"
[System.IO.File]::WriteAllText($pdf, "%PDF-1.4 test e-Campus")

# RP-02 : publication fichier par l'enseignant affecte (ens 1 -> affectation user 5)
$pubFile = New-Ressource $TE1 @("-F", "Titre=Cours test API", "-F", "Type=Support de cours",
                               "-F", "Chapitre=Chapitre 1", "-F", "Description=Depose via test",
                               "-F", "Fichier=@$pdf")
Check "RP-02 publication fichier (enseignant affecte) -> 200" ($pubFile.code -eq "200" -and $pubFile.data) "code=$($pubFile.code)"
$idRess = if ($pubFile.data) { $pubFile.data.id } else { 0 }

# RP-02 : lien externe (multipart : [FromForm])
$pubLien = New-Ressource $T @("-F", "Titre=Lien test", "-F", "Type=Lien",
                              "-F", "Lien=https://cours.example.org/video")
Check "RP-02 publication lien externe -> 200" ($pubLien.code -eq "200" -and $pubLien.data) "code=$($pubLien.code)"
$idLien = if ($pubLien.data) { $pubLien.data.id } else { 0 }

$noTitre = New-Ressource $T @("-F", "Titre=", "-F", "Type=Support de cours", "-F", "Lien=https://x.org")
Check "Titre requis -> 400" ($noTitre.code -eq "400") "code=$($noTitre.code)"

$noContent = New-Ressource $T @("-F", "Titre=Sans contenu", "-F", "Type=Support de cours")
Check "Ni fichier ni lien -> 400" ($noContent.code -eq "400") "code=$($noContent.code)"

$badType = New-Ressource $T @("-F", "Titre=Type invalide", "-F", "Type=Zorglub", "-F", "Lien=https://x.org")
Check "Type invalide (RP-06) -> 400" ($badType.code -eq "400") "code=$($badType.code)"

$exe = Join-Path $dir "virus.exe"
[System.IO.File]::WriteAllText($exe, "MZ test")
$badExt = New-Ressource $T @("-F", "Titre=Exe refuse", "-F", "Type=Autre", "-F", "Fichier=@$exe")
Check "Extension refusee .exe (RP-06) -> 400" ($badExt.code -eq "400") "code=$($badExt.code)"

$big = Join-Path $dir "gros.bin"
[System.IO.File]::WriteAllBytes($big, (New-Object byte[] (21 * 1024 * 1024)))
$bigRes = New-Ressource $T @("-F", "Titre=Trop gros", "-F", "Type=Autre", "-F", "Fichier=@$big")
Check "Fichier > 20 Mo refuse (RP-06) -> 400" ($bigRes.code -eq "400") "code=$($bigRes.code)"

# RG-09 : enseignant non affecte a l'enseignement 1
$rg09 = New-Ressource $TE2 @("-F", "Titre=Test RG-09", "-F", "Type=Autre", "-F", "Lien=https://x.org")
Check "RG-09 enseignant non affecte -> 403" ($rg09.code -eq "403") "code=$($rg09.code)"
$rg09msg = ""
if ($rg09.data) { $rg09msg = $rg09.data.message }
Check "RG-09 message mentionne RG-09" ($rg09msg -match "RG-09") "msg=$rg09msg"

# Etudiant : lecture seule (RP-02)
$etuPost2 = New-Ressource $TT @("-F", "Titre=Etudiant publie", "-F", "Type=Autre", "-F", "Lien=https://x.org")
Check "RP-02 etudiant ne publie pas -> 403" ($etuPost2.code -eq "403") "code=$($etuPost2.code)"

# RP-05 : telechargement
$dl = Invoke-Api GET "$Base/api/v1/ressources/$idRess/telecharger" $null $T
Check "RP-05 telechargement admin -> 200" ($dl.status -eq 200) "status=$($dl.status)"

$dlEtu = Invoke-Api GET "$Base/api/v1/ressources/$idRess/telecharger" $null $TT
Check "RP-05 telechargement etudiant (classe concernee) -> 200" ($dlEtu.status -eq 200) "status=$($dlEtu.status)"

$dlEnseignant = Invoke-Api GET "$Base/api/v1/ressources/$idRess/telecharger" $null $TE1
Check "RP-05 telechargement enseignant affecte -> 200" ($dlEnseignant.status -eq 200) "status=$($dlEnseignant.status)"

$dlLien = Invoke-Api GET "$Base/api/v1/ressources/$idLien/telecharger" $null $T
Check "Telechargement d'un lien externe -> 400" ($dlLien.status -eq 400) "status=$($dlLien.status)"

$dlMissing = Invoke-Api GET "$Base/api/v1/ressources/999999/telecharger" $null $T
Check "Telechargement ressource inexistante -> 404" ($dlMissing.status -eq 404) "status=$($dlMissing.status)"

# Consultation par l'enseignant affecte / non affecte
$e1Get = Invoke-Api GET "$Base/api/v1/enseignements/1/ressources" $null $TE1
Check "GET ressources comme enseignant affecte -> 200" ($e1Get.status -eq 200) "status=$($e1Get.status)"
$e2Get = Invoke-Api GET "$Base/api/v1/enseignements/1/ressources" $null $TE2
Check "GET ressources comme enseignant non affecte -> 403" ($e2Get.status -eq 403) "status=$($e2Get.status)"

# RP-04 : modification / masquage
$updRess = Invoke-Api PUT "$Base/api/v1/ressources/$idRess" @{ titre = "Cours test API modifie"; description = "maj"; chapitre = "Chapitre 2"; visible = $false } $TE1
Check "RP-04 modification + masquage -> 200" ($updRess.status -eq 200 -and $updRess.data.visible -eq $false) "status=$($updRess.status)"

$etuApresMasque = Invoke-Api GET "$Base/api/v1/enseignements/1/ressources" $null $TT
$vuParEtu = (@($etuApresMasque.data) | Where-Object { $_.id -eq $idRess }).Count
Check "RP-05 etudiant ne voit plus la ressource masquee" ($vuParEtu -eq 0) "vu=$vuParEtu"

$dlMasque = Invoke-Api GET "$Base/api/v1/ressources/$idRess/telecharger" $null $TT
Check "RP-05 telechargement ressource masquee par etudiant -> 403" ($dlMasque.status -eq 403) "status=$($dlMasque.status)"

# Etudiant hors classe : enseignement 7 = classe 2, etudiants en classe 1
$etuAutreClasse = Invoke-Api GET "$Base/api/v1/enseignements/7/ressources" $null $TT
Check "RP-05 etudiant hors classe -> 403" ($etuAutreClasse.status -eq 403) "status=$($etuAutreClasse.status)"

# Suppression
$delRessEtu = Invoke-Api DELETE "$Base/api/v1/ressources/$idRess" $null $TT
Check "DELETE ressource par etudiant -> 403" ($delRessEtu.status -eq 403) "status=$($delRessEtu.status)"
$delRess = Invoke-Api DELETE "$Base/api/v1/ressources/$idRess" $null $TE1
Check "RP-04 suppression par enseignant affecte -> 204" ($delRess.status -eq 204) "status=$($delRess.status)"
$dlApres = Invoke-Api GET "$Base/api/v1/ressources/$idRess/telecharger" $null $T
Check "Telechargement apres suppression -> 404" ($dlApres.status -eq 404) "status=$($dlApres.status)"

# RG-10 : ressource sur annee cloturee (enseignement 4, annee 3)
docker exec e-campus-db-1 mysql -uroot -pecampus_root_pwd -D ecampus -e "UPDATE AnneesAcademiques SET Statut='Cloturee' WHERE Id=3;" 2>$null | Out-Null
$clotOut = Join-Path (Join-Path $env:TEMP "ecampus-tests") "clot.json"
$clotCode = curl.exe -s -o $clotOut -w "%{http_code}" -X POST "$Base/api/v1/enseignements/4/ressources" `
    -H "Authorization: Bearer $T" -F "Titre=Sur annee cloturee" -F "Type=Autre" -F "Lien=https://x.org" 2>$null
$clotMsg = ""
if (Test-Path $clotOut) { try { $clotMsg = (Get-Content $clotOut -Raw | ConvertFrom-Json).message } catch { } }
Check "RG-10 ressource sur annee cloturee -> 400" ($clotCode -eq "400") "code=$clotCode"
Check "RG-10 message 'lecture seule'" ($clotMsg -match "lecture seule") "msg=$clotMsg"
docker exec e-campus-db-1 mysql -uroot -pecampus_root_pwd -D ecampus -e "UPDATE AnneesAcademiques SET Statut='Brouillon' WHERE Id=3;" 2>$null | Out-Null

# Fiche de consultation (CO-01) contient les ressources
$fiche = Invoke-Api GET "$Base/api/v1/consultation/fiche/1" $null $T
Check "CO-01 fiche enseignement -> 200 avec ressources" ($fiche.status -eq 200 -and $null -ne $fiche.data.ressources) "status=$($fiche.status)"

# ---------- Nettoyage ----------
Write-Host "`n=== NETTOYAGE ===" -ForegroundColor Cyan
if ($idClot) { $null = Invoke-Api DELETE "$Base/api/v1/emplois-du-temps/$idClot" $null $TR }
# Creneau 4 : remis dans son etat initial (Mardi 10-12, brouillon)
$null = Invoke-Api PUT "$Base/api/v1/emplois-du-temps/4" @{ enseignementId = 7; jour = "Mardi"; heureDebut = "10:00:00"; heureFin = "12:00:00"; salleId = $null } $TR
if ($idLien) { $null = Invoke-Api DELETE "$Base/api/v1/ressources/$idLien" $null $T }
Remove-Item $big, $exe, $pdf -Force -ErrorAction SilentlyContinue

# ---------- Bilan ----------
Write-Host "`n================ BILAN ================" -ForegroundColor Cyan
Write-Host "Reussis : $script:pass" -ForegroundColor Green
Write-Host "Echecs  : $script:fail" -ForegroundColor $(if ($script:fail -eq 0) { "Green" } else { "Red" })
if ($script:fail -gt 0) {
    Write-Host "`nDetails des echecs :" -ForegroundColor Red
    $script:echecs | ForEach-Object { Write-Host "  - $_" -ForegroundColor Red }
    exit 1
}
Write-Host "Tous les tests sont passes." -ForegroundColor Green
exit 0
