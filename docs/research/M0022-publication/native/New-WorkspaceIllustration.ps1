param($PowerPointApplication,[Parameter(Mandatory=$true)][string]$OutputPath)
# A fixed illustrative raster, not an alleged screenshot or a UI mockup of an existing product.
# Invoke with the existing owned native PowerPoint application. This is independent of the report/deck proofs.
. (Join-Path $PSScriptRoot 'Office.Seed.ps1')
if(Test-Path -LiteralPath $OutputPath){throw 'Refusing to overwrite source artwork.'}
$p=$null
try{
    $p=$PowerPointApplication.Presentations.Add(-1)
    $p.PageSetup.SlideSize=7; $p.PageSetup.SlideWidth=960; $p.PageSetup.SlideHeight=540
    $s=$p.Slides.Add(1,12) # ppLayoutBlank for the illustration only
    $s.FollowMasterBackground=0; $s.Background.Fill.Solid(); $s.Background.Fill.ForeColor.RGB=$script:White
    function Add-IllustrationText($x,$y,$w,$h,[string]$text,[int]$size,[int]$color,[bool]$bold){
        $sh=$s.Shapes.AddTextbox(1,$x,$y,$w,$h); $sh.TextFrame.AutoSize=0
        $sh.TextFrame.TextRange.Text=$text; $sh.TextFrame.TextRange.Font.Name='Calibri'
        $sh.TextFrame.TextRange.Font.Size=$size; $sh.TextFrame.TextRange.Font.Color.RGB=$color
        $sh.TextFrame.TextRange.Font.Bold=$(if($bold){-1}else{0}); $sh.Fill.Visible=0; $sh.Line.Visible=0
    }
    function Add-IllustrationPanel($x,$y,$w,$h,[int]$color){
        $b=$s.Shapes.AddShape(1,$x,$y,$w,$h); $b.Fill.Solid(); $b.Fill.ForeColor.RGB=$color; $b.Line.Visible=0
    }
    Add-IllustrationText 32 22 900 48 'WORKSPACE ANATOMY' 32 $script:Navy $true
    Add-IllustrationText 35 75 885 32 'Authoring inputs' 20 $script:Teal $true
    Add-IllustrationPanel 40 122 540 330 $script:Mist
    Add-IllustrationText 61 138 490 40 'YADG.md' 29 $script:Navy $true
    Add-IllustrationText 62 191 510 45 'chapters/     slides/' 24 $script:Body $false
    Add-IllustrationText 62 246 510 45 'YadgTemplates/' 24 $script:Body $false
    Add-IllustrationText 62 301 510 45 'images/       themes/' 24 $script:Body $false
    Add-IllustrationText 62 382 510 44 'Maintain these together.' 19 $script:Slate $false
    Add-IllustrationText 618 75 315 32 'Derived results' 20 $script:Teal $true
    Add-IllustrationPanel 610 122 310 330 $script:PaleTeal
    Add-IllustrationText 623 148 285 260 ("YadgPreWords"+[char]13+"YadgPresentations"+[char]13+"YadgWords"+[char]13+"YadgPdfs") 23 $script:Navy $false
    Add-IllustrationText 37 472 890 45 'Illustrative resource map — not a filesystem screenshot.' 17 $script:Slate $false
    $s.Export([IO.Path]::GetFullPath($OutputPath),'PNG',1440,810)
    $p.Saved=-1
} finally {if($p){$p.Close()}}
