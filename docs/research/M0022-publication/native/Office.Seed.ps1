# Development-time native Office technical seed. Dot-source, do not run as a product command.
# These routines operate on documents/slides owned by the caller, created in real desktop Office.
# Source-reviewed, not executed on the planner host. Use the fixed plans and the existing Office fixture patterns.
$ErrorActionPreference = 'Stop'

function Get-OfficeRgb([string]$hex) {
    $h = $hex.TrimStart('#')
    if ($h -notmatch '^[0-9a-fA-F]{6}$') { throw "Invalid RGB $hex" }
    return [int]([Convert]::ToInt32($h.Substring(0,2),16) + 256 * [Convert]::ToInt32($h.Substring(2,2),16) + 65536 * [Convert]::ToInt32($h.Substring(4,2),16))
}
$script:Navy = Get-OfficeRgb '#142C46'
$script:Teal = Get-OfficeRgb '#147D85'
$script:Slate = Get-OfficeRgb '#526477'
$script:Mist = Get-OfficeRgb '#E7EEF4'
$script:PaleTeal = Get-OfficeRgb '#EFF7F6'
$script:Divider = Get-OfficeRgb '#B8CAD5'
$script:White = Get-OfficeRgb '#FFFFFF'
$script:Body = Get-OfficeRgb '#25374A'

function Add-WdParagraph($doc, [string]$text, $style) {
    # Insert before the final empty paragraph, retaining a trailing paragraph for subsequent operations.
    $start = [int]$doc.Content.End - 1
    $r = $doc.Range($start,$start)
    $r.InsertAfter($text + [char]13)
    $p = $doc.Range($start,$start).Paragraphs.Item(1)
    $p.Range.Style = $style
    return $p
}
function Find-WdText($doc,[string]$literal) {
    $r = $doc.Content.Duplicate
    $f = $r.Find
    $f.ClearFormatting()
    $f.Text = $literal
    $f.Forward = $true
    $f.Wrap = 0 # wdFindStop
    $f.MatchWildcards = $false
    $f.MatchCase = $true
    if (-not $f.Execute()) { throw "Missing exact Word text: $literal" }
    return $r
}
function Add-WdNativeField($doc,$range,[string]$instruction) {
    # wdFieldEmpty = -1; Word creates actual field delimiters/instruction/result.
    return $doc.Fields.Add($range,-1,$instruction,$false)
}
function New-WdOutline($doc) {
    $lt = $doc.ListTemplates.Add($true,'YadgOutline')
    for ($i=1; $i -le 9; $i++) {
        $s = $doc.Styles.Item(-1-$i) # wdStyleHeading1=-2, ... Heading9=-10
        $level = $lt.ListLevels.Item($i)
        $level.NumberStyle = 0 # wdListNumberStyleArabic
        $level.NumberFormat = ((1..$i | ForEach-Object { "%$_" }) -join '.')
        $level.TrailingCharacter = 0 # tab
        $level.NumberPosition = 0
        $level.TextPosition = [single](24 + 6*$i)
        $level.TabPosition = $level.TextPosition
        $level.ResetOnHigher = $i-1
        $level.LinkedStyle = [string]$s.NameLocal
        $s.LinkToListTemplate($lt,$i)
        $s.Font.Name = 'Calibri'
        $s.Font.Color = $(if($i -eq 1){$script:Navy}else{$script:Teal})
        $s.Font.Size = $(if($i -eq 1){25}elseif($i -eq 2){15}else{12})
        $s.Font.Bold = -1
        $s.ParagraphFormat.KeepWithNext = -1
        $s.ParagraphFormat.SpaceBefore = $(if($i -eq 1){14}else{10})
        $s.ParagraphFormat.SpaceAfter = 6
        $s.ParagraphFormat.OutlineLevel = $i
    }
    return $lt
}
function New-WdItemList($doc,[bool]$ordered) {
    $name = if ($ordered) { 'YadgOrdered' } else { 'YadgBullet' }
    $lt = $doc.ListTemplates.Add($true,$name)
    for($i=1;$i -le 9;$i++){
        $lv = $lt.ListLevels.Item($i)
        $lv.NumberStyle = $(if($ordered){0}else{23}) # Arabic / bullet
        $lv.NumberFormat = $(if($ordered){"%$i."}else{[string][char]0x2022})
        $lv.Font.Name = 'Calibri'
        $lv.TrailingCharacter = 0
        $lv.NumberPosition = 12 + ($i-1)*15
        $lv.TextPosition = $lv.NumberPosition + 15
        $lv.TabPosition = $lv.TextPosition
        $lv.ResetOnHigher = $i-1
    }
    return $lt
}
function Set-WdListParagraph($paragraph,$listTemplate,[int]$level,[bool]$continuePrevious) {
    # wdListApplyToSelection=2, wdWord9ListBehavior=1. Word writes native numPr/list definitions.
    $paragraph.Range.ListFormat.ApplyListTemplateWithLevel($listTemplate,$continuePrevious,2,1,$level)
}
function Set-WdProofStyles($doc) {
    # Point conversion, A4 portrait. No machine template or Normal.dotm modification.
    $mm = 72.0/25.4
    $doc.PageSetup.PageWidth = [single](210*$mm)
    $doc.PageSetup.PageHeight = [single](297*$mm)
    $doc.PageSetup.LeftMargin = [single](24*$mm)
    $doc.PageSetup.RightMargin = [single](24*$mm)
    $doc.PageSetup.TopMargin = [single](23*$mm)
    $doc.PageSetup.BottomMargin = [single](22*$mm)
    $doc.PageSetup.HeaderDistance = [single](10*$mm)
    $doc.PageSetup.FooterDistance = [single](10*$mm)
    $doc.Sections.Item(1).PageSetup.DifferentFirstPageHeaderFooter = -1
    $normal = $doc.Styles.Item(-1)
    $normal.Font.Name='Calibri'; $normal.Font.Size=11; $normal.Font.Color=$script:Body
    $normal.ParagraphFormat.LineSpacingRule=5 # wdLineSpaceMultiple
    $normal.ParagraphFormat.LineSpacing=13.8 # 1.15
    $normal.ParagraphFormat.SpaceAfter=8
    $normal.ParagraphFormat.WidowControl=-1
    $outline = New-WdOutline $doc
    $code = $doc.Styles.Add('Yadg Code Inline',2)
    $code.Font.Name='Courier New'; $code.Font.Size=10; $code.Font.Color=$script:Navy
    $block = $doc.Styles.Add('Yadg Code Block',1)
    $block.BaseStyle=$normal; $block.Font.Name='Courier New'; $block.Font.Size=10
    $block.ParagraphFormat.LeftIndent=[single](4*$mm); $block.ParagraphFormat.SpaceAfter=0
    $block.ParagraphFormat.Shading.BackgroundPatternColor=$script:Mist
    $quote=$doc.Styles.Add('Yadg Quote',1)
    $quote.BaseStyle=$normal; $quote.Font.Italic=-1
    $quote.ParagraphFormat.LeftIndent=[single](5*$mm)
    $quote.ParagraphFormat.Borders.Item(-2).LineStyle=1 # wdBorderLeft / single
    $quote.ParagraphFormat.Borders.Item(-2).Color=$script:Teal
    $caption=$doc.Styles.Item(-35) # wdStyleCaption
    $caption.Font.Name='Calibri'; $caption.Font.Size=9; $caption.Font.Color=$script:Slate
    $caption.Font.Italic=0; $caption.ParagraphFormat.SpaceBefore=4; $caption.ParagraphFormat.SpaceAfter=10
    $tableStyle=$doc.Styles.Add('Yadg Native Table',3) # wdStyleTypeTable
    $tableStyle.Font.Name='Calibri'; $tableStyle.Font.Size=10.5; $tableStyle.Font.Color=$script:Body
    $first=$tableStyle.Table.Condition(0) # wdFirstRow
    $first.Font.Bold=-1; $first.Font.Color=$script:White
    $first.Shading.BackgroundPatternColor=$script:Navy
    # Use a real conditional table style: Yadg.Word.CreateTable selects the style and FirstRow table look.
    $header=$doc.Sections.Item(1).Headers.Item(1).Range
    $header.Text='YADG  /  ENGINEERING & AUTHORING'
    $header.Font.Name='Calibri'; $header.Font.Size=9; $header.Font.Color=$script:Slate
    $header.ParagraphFormat.Borders.Item(-3).LineStyle=1 # bottom
    $header.ParagraphFormat.Borders.Item(-3).Color=$script:Divider
    $footer=$doc.Sections.Item(1).Footers.Item(1).Range
    $footer.Text='YADG  /  '
    $footer.Font.Name='Calibri'; $footer.Font.Size=9; $footer.Font.Color=$script:Slate
    $fr=$footer.Duplicate; $fr.End=$fr.End-1; $fr.Collapse(0)
    $null=$footer.Fields.Add($fr,33) # PAGE
    return [pscustomobject]@{
        Normal=$normal; Outline=$outline; CodeInline=$code; CodeBlock=$block; Quote=$quote; Caption=$caption;
        Table=$tableStyle; Ordered=(New-WdItemList $doc $true); Bullet=(New-WdItemList $doc $false)
    }
}
function Add-WdCaption($doc,$styles,[string]$sequence,[string]$text,[string]$bookmark) {
    if($sequence -notin @('Figure','Table')){throw 'Unexpected sequence.'}
    $label = "$sequence "
    $sentinel = 'SEQPLACE' + [guid]::NewGuid().ToString('N')
    $p = Add-WdParagraph $doc ($label+$sentinel+': '+$text) $styles.Caption
    $r = Find-WdText $doc $sentinel
    $field = Add-WdNativeField $doc $r ('SEQ '+$sequence+' \* ARABIC')
    $null=$field.Update()
    if($bookmark) {
        $end=[int]$field.Result.End+1
        $null=$doc.Bookmarks.Add($bookmark,$doc.Range($p.Range.Start,$end))
    }
    return $p
}
function Add-WdIndex($doc,$styles,[string]$title,[string]$instruction) {
    $p=Add-WdParagraph $doc $title $styles.Normal
    $p.Range.Font.Name='Calibri'; $p.Range.Font.Size=15; $p.Range.Font.Bold=-1; $p.Range.Font.Color=$script:Teal
    $p.Range.ParagraphFormat.KeepWithNext=-1
    $token='INDEXPLACE'+[guid]::NewGuid().ToString('N')
    $null=Add-WdParagraph $doc $token $styles.Normal
    $null=Add-WdNativeField $doc (Find-WdText $doc $token) $instruction
}
function Set-WdCellText($cell,[string]$text) {
    $r=$cell.Range.Duplicate; $r.End=$r.End-2 # preserve paragraph/cell-end markers
    $r.Text=$text
}
function Add-WdPrototypeCopy($template,$proofParagraph,[int]$at,[string]$prototypeId,[string]$oldText,[string]$newText) {
    # The independent proof remains open read-only. Copy its actual native paragraph (including real SEQ or list).
    $opening='{{yadg:prototype:'+$prototypeId+'}}'+[char]13
    $closing='{{/yadg:prototype:'+$prototypeId+'}}'+[char]13
    $r=$template.Range($at,$at); $r.InsertAfter($opening)
    $start=$at+$opening.Length
    $r=$template.Range($start,$start)
    $r.FormattedText=$proofParagraph.Range.FormattedText
    $r=$template.Range($start,$start).Paragraphs.Item(1).Range
    $end=$r.End
    # Locate the old content only within the copied paragraph, not a label/field or earlier unrelated paragraph.
    $f=$r.Duplicate; $find=$f.Find; $find.ClearFormatting(); $find.Text=$oldText; $find.Wrap=0; $find.MatchWildcards=$false; $find.MatchCase=$true
    if(-not $find.Execute()){throw "Copied prototype text missing: $prototypeId"}
    $f.Text=$newText
    $r=$template.Range($start,$start).Paragraphs.Item(1).Range
    # Remove proof identity bookmarks from the copied example (field itself stays).
    $marks=@($r.Bookmarks | ForEach-Object { $_ })
    foreach($bm in $marks){$bm.Delete()}
    $end=$r.End
    $tail=$template.Range($end,$end); $tail.InsertAfter($closing)
    return ($end+$closing.Length)
}
function Set-WdPreparedTablePrototype($table,[string]$id) {
    if($table.Rows.Count -lt 2 -or $table.Columns.Count -ne 2){throw 'Expected ordinary two-column proof table.'}
    for($r=$table.Rows.Count;$r -ge 3;$r--){$table.Rows.Item($r).Delete()}
    # Preserve the actual first body row as the formatting example.
    for($c=1;$c -le 2;$c++){Set-WdCellText $table.Cell(2,$c) '{{cell}}'}
    $marker=$table.Rows.Add($table.Rows.Item(2))
    Set-WdCellText $marker.Cells.Item(1) ('{{table-rows:'+$id+'}}')
    Set-WdCellText $marker.Cells.Item(2) ''
}
function Complete-WdProof($doc,[string]$docx,[string]$pdf) {
    # Invoke after all targets/fields exist. No fake cached results. Word-native PDF is visual evidence.
    $doc.Repaginate()
    $null=$doc.Fields.Update()
    foreach($t in $doc.TablesOfContents){$null=$t.Update()}
    foreach($t in $doc.TablesOfFigures){$null=$t.Update()}
    $doc.Repaginate()
    foreach($t in $doc.TablesOfContents){$null=$t.UpdatePageNumbers()}
    $doc.SaveAs2($docx,16)
    $doc.ExportAsFixedFormat($pdf,17)
}
function New-PptTextRegion($slide,[string]$name,$geometry,[bool]$panel=$true) {
    $x,$y,$w,$h = $geometry.rect
    $p=[single]$geometry.pad
    if($panel -and $p -gt 0){
        $bg=$slide.Shapes.AddShape(1,$x,$y,$w,$h)
        $bg.Name="Static panel $name"; $bg.Fill.Solid(); $bg.Fill.ForeColor.RGB=$script:Mist; $bg.Line.Visible=0
        $rule=$slide.Shapes.AddShape(1,$x,$y,$w,4)
        $rule.Name="Static accent $name"; $rule.Fill.Solid(); $rule.Fill.ForeColor.RGB=$script:Teal; $rule.Line.Visible=0
    }
    $shape=$slide.Shapes.AddTextbox(1,$x+$p,$y+$p,$w-2*$p,$h-2*$p)
    $shape.Name="Region $name"
    $shape.Fill.Visible=0; $shape.Line.Visible=0
    $tf=$shape.TextFrame; $tf.AutoSize=0; $tf.WordWrap=-1
    $tf.MarginLeft=0; $tf.MarginRight=0; $tf.MarginTop=0; $tf.MarginBottom=0
    return $shape
}
function Set-PptParagraphRole($range,[single]$size,[int]$rgb,[bool]$bold,[bool]$bullet) {
    $range.Font.Name='Calibri'; $range.Font.Size=$size; $range.Font.Color.RGB=$rgb
    $range.Font.Bold=$(if($bold){-1}else{0})
    $range.ParagraphFormat.Bullet.Visible=$(if($bullet){-1}else{0})
    $range.ParagraphFormat.SpaceBefore=0
    $range.ParagraphFormat.SpaceAfter=6
}
function Set-PptRegionPrototype($shape,[string]$id,$geometry,[bool]$dark=$false) {
    # Dedicated marker paragraph, ordinary first sample, distinct larger heading, actual native bullet,
    # and one separate literal code role sample run. No code role in marker paragraph.
    $tr=$shape.TextFrame.TextRange
    $tr.Text=@(('{{'+$id+'}}'),'ordinary paragraph example','content heading example','list formatting example','{{codeInline}}') -join [char]13
    $rgb=if($dark){$script:White}else{$script:Navy}
    Set-PptParagraphRole ($tr.Paragraphs(1)) $geometry.body $rgb $false $false
    Set-PptParagraphRole ($tr.Paragraphs(2)) $geometry.body $rgb $false $false
    Set-PptParagraphRole ($tr.Paragraphs(3)) $geometry.heading $rgb $true $false
    $bullet=$tr.Paragraphs(4)
    Set-PptParagraphRole $bullet $geometry.body $rgb $false $true
    $bullet.IndentLevel=1
    # Native paragraph bullet and actual formatting sample; no typed bullet symbol.
    $bullet.ParagraphFormat.Bullet.Character=8226
    $cp=$tr.Paragraphs(5)
    Set-PptParagraphRole $cp $geometry.body $rgb $false $false
    $cp.Font.Name='Courier New'
}
function Set-PptTablePrototype($slide,$proofTable,$geometry,[int]$bodyCount) {
    # Derive in the copied slide: retain native table header/body examples, actual column proportions.
    # The existing M0018 native script creates a 2-row frame at full geometry then sets row heights.
    # If row deletion/resize shrinks serialized frame, recreate the native two-row table in this copied
    # slide from the actual proof's header/body formatting, using AddTable at the full geometry.
    $frame=$proofTable
    for($i=$frame.Table.Rows.Count;$i -ge 3;$i--){$frame.Table.Rows.Item($i).Delete()}
    $x,$y,$w,$h=$geometry.rect
    $frame.Left=$x; $frame.Top=$y; $frame.Width=$w; $frame.Height=$h
    $rh=[single]([Math]::Floor($h/($bodyCount+1))-2)
    $frame.Table.Rows.Item(1).Height=$rh; $frame.Table.Rows.Item(2).Height=$rh
    for($c=1;$c -le 2;$c++){$frame.Table.Columns.Item($c).Width=[single]($w*$geometry.columns[$c-1])}
    $frame.Table.Cell(1,1).Shape.TextFrame.TextRange.Text='{{table}}'
    # Existing other proof example cell text is a formatting sample and is replaced by YADG.
    return $frame
}
function Add-PptPrototypeMarker($slide,[string]$id) {
    $m=$slide.Shapes.AddTextbox(1,820,8,132,16)
    $m.Name="YADG prototype $id"; $m.TextFrame.TextRange.Text=('{{slide:'+$id+'}}')
    $m.TextFrame.TextRange.Font.Size=6
    $m.Fill.Visible=0; $m.Line.Visible=0
}
function Add-PptContainedPicture($slide,[string]$path,$rect,[string]$alt) {
    $x,$y,$w,$h=$rect
    # Add native picture at intrinsic size; scale uniformly within the actual prototype region.
    $p=$slide.Shapes.AddPicture($path,0,-1,$x,$y,-1,-1)
    $p.LockAspectRatio=-1
    $factor=[Math]::Min($w/$p.Width,$h/$p.Height)
    $p.Width=[single]($p.Width*$factor)
    $p.Left=[single]($x+($w-$p.Width)/2); $p.Top=[single]($y+($h-$p.Height)/2)
    $p.AlternativeText=$alt
    return $p
}
function Export-PptProof($presentation,[string]$pptx,[string]$renderDir) {
    $presentation.SaveAs($pptx,24)
    New-Item -ItemType Directory -Path $renderDir -Force | Out-Null
    foreach($s in $presentation.Slides){$s.Export((Join-Path $renderDir ('slide-{0:00}.png' -f $s.SlideIndex)),'PNG',1440,810)}
}
