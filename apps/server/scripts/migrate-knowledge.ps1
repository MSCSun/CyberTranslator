$ErrorActionPreference = "Stop"
$root = "f:\cursorProject\90\apps\server"
$apiKnowledge = Join-Path $root "CyberTranslator.Api\Services\Knowledge"
$bizRoot = Join-Path $root "src\CyberTranslator.Business.Knowledge"
$infraRoot = Join-Path $root "src\CyberTranslator.Infrastructure"

# Clean target dirs (keep csproj)
@("Abstractions","Models","Options","Services","Services\Parsers","DependencyInjection") | ForEach-Object {
    $p = Join-Path $bizRoot $_
    if (Test-Path $p) { Remove-Item $p -Recurse -Force }
    New-Item -ItemType Directory -Path $p -Force | Out-Null
}

function Transform-Content([string]$content) {
    $content = $content -replace 'using CyberTranslator\.Api\.Options;', 'using CyberTranslator.Business.Knowledge.Options;'
    $content = $content -replace 'using CyberTranslator\.Api\.Models;', 'using CyberTranslator.Business.Knowledge.Models;'
    $content = $content -replace 'using CyberTranslator\.Api\.Infrastructure\.Entities;', 'using CyberTranslator.Infrastructure.Entities;'
    $content = $content -replace 'using CyberTranslator\.Api\.Infrastructure\.Persistence;', 'using CyberTranslator.Infrastructure.Persistence;'
    $content = $content -replace 'using CyberTranslator\.Api\.Infrastructure\.Abstractions;', 'using CyberTranslator.Infrastructure.Abstractions;'
    $content = $content -replace 'using CyberTranslator\.Api\.Services\.Music;', 'using CyberTranslator.Core.Media;'
    $content = $content -replace '\bOllamaLLMClient\b', 'ILLMClient'
    $content = $content -replace '\bModelRouter\b', 'IModelRouter'
    $content = $content -replace '\bIOllamaClient\b', 'IEmbeddingClient'
    $content = $content -replace '\bMusicAudioProbeService\b', 'AudioProbeService'
    $content = $content -replace 'private readonly DramaOptions _dramaOptions;', 'private readonly IFfmpegPathProvider _ffmpegPath;'
    $content = $content -replace 'IOptions<DramaOptions> dramaOptions,', 'IFfmpegPathProvider ffmpegPath,'
    $content = $content -replace '_dramaOptions = dramaOptions\.Value;', '_ffmpegPath = ffmpegPath;'
    $content = $content -replace '_dramaOptions\.FfmpegPath', '_ffmpegPath.FfmpegPath'
    if ($content -notmatch 'using CyberTranslator\.Core\.Llm') {
        if ($content -match '\bILLMClient\b|\bIModelRouter\b|\bIEmbeddingClient\b|\bModelPurpose\b|\bVisionImageInput\b|\bResolvedModel\b') {
            $content = "using CyberTranslator.Core.Llm;`n" + $content
        }
    }
    if ($content -match '\bAudioProbeService\b|\bIWhisperTranscriptionClient\b|\bWhisperSegment\b' -and $content -notmatch 'using CyberTranslator\.Core\.Media') {
        $content = "using CyberTranslator.Core.Media;`n" + $content
    }
    if ($content -match '\bQdrantOptions\b' -and $content -notmatch 'using CyberTranslator\.Core\.Options') {
        $content = "using CyberTranslator.Core.Options;`n" + $content
    }
    if ($content -match '\bIKnowledgeChatStore\b' -and $content -notmatch 'using CyberTranslator\.Infrastructure\.Abstractions') {
        $content = "using CyberTranslator.Infrastructure.Abstractions;`n" + $content
    }
    return $content
}

function Write-BizFile($relPath, $content, $ns) {
    $content = Transform-Content $content
    if ($content -notmatch 'namespace ') {
        $content = "namespace $ns;`n`n" + $content
    } else {
        $content = $content -replace 'namespace CyberTranslator\.Api\.Services\.Knowledge;', "namespace $ns;"
    }
    $full = Join-Path $bizRoot $relPath
    $dir = Split-Path $full -Parent
    if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }
    Set-Content -Path $full -Value $content -Encoding UTF8
}

# --- Models from KnowledgeModels.cs ---
$modelsFile = Join-Path $root "CyberTranslator.Api\Models\KnowledgeModels.cs"
$modelsContent = Get-Content $modelsFile -Raw
$modelTypes = [regex]::Matches($modelsContent, '(?m)^public (?:static class|sealed record) (\w+)') | ForEach-Object { $_.Groups[1].Value }
foreach ($type in $modelTypes) {
    if ($type -match 'Status$|JobType$|GraphExtractStatus$|ExtractJobStatus$') {
        # static class constants
        $m = [regex]::Match($modelsContent, "(?ms)(public static class $type\s*\{.*?\n\})")
        if ($m.Success) {
            Write-BizFile "Models\$type.cs" $m.Value "CyberTranslator.Business.Knowledge.Models"
        }
    } else {
        $m = [regex]::Match($modelsContent, "(?ms)(public sealed record $type\s*\(.*?\);)")
        if ($m.Success) {
            Write-BizFile "Models\$type.cs" $m.Value "CyberTranslator.Business.Knowledge.Models"
        }
    }
}

# --- Options split ---
$optsFile = Join-Path $root "CyberTranslator.Api\Options\KnowledgeOptions.cs"
$optsContent = Get-Content $optsFile -Raw
$optTypes = @('KnowledgeOptions','KnowledgeImageCaptionOptions','KnowledgeAliyunOcrOptions','KnowledgeMultimodalEmbedOptions','KnowledgeGraphOptions')
foreach ($type in $optTypes) {
    $m = [regex]::Match($optsContent, "(?ms)(public sealed class $type\s*\{.*?\n\})")
    if ($m.Success) {
        Write-BizFile "Options\$type.cs" $m.Value "CyberTranslator.Business.Knowledge.Options"
    }
}

# --- Interface files to Abstractions ---
$interfaceFiles = @{
    'IDocumentParser.cs' = @('IDocumentParser')
    'LayoutOcrClient.cs' = @('ILayoutOcrClient')
    'MultimodalEmbedClient.cs' = @('IMultimodalEmbedClient')
    'KnowledgeVectorStore.cs' = @('IKnowledgeVectorStore')
    'Neo4jKnowledgeGraphStore.cs' = @('IKnowledgeGraphStore')
    'KnowledgeUrlFetcher.cs' = @('IKnowledgeUrlFetcher')
    'KnowledgeModalityRouter.cs' = @('IKnowledgeModalityRouter')
    'KnowledgeImageCaptionService.cs' = @('IKnowledgeImageCaptionService')
    'KnowledgeExtractService.cs' = @('IKnowledgeExtractService')
    'KnowledgeQueryRefineService.cs' = @('IKnowledgeQueryRefineService')
    'KnowledgeGraphExtractService.cs' = @('IKnowledgeGraphExtractService')
    'DocumentImageExtractor.cs' = @('IDocumentImageExtractor')
    'KnowledgeService.cs' = @('IKnowledgeService')
}

foreach ($kv in $interfaceFiles.GetEnumerator()) {
    $src = Join-Path $apiKnowledge $kv.Key
    if (-not (Test-Path $src)) { continue }
    $raw = Get-Content $src -Raw
    foreach ($iface in $kv.Value) {
        $m = [regex]::Match($raw, "(?ms)(public interface $iface\s*\{.*?\n\})")
        if ($m.Success) {
            Write-BizFile "Abstractions\$iface.cs" $m.Value "CyberTranslator.Business.Knowledge.Abstractions"
        }
    }
}

# IKnowledgeProgressNotifier from KnowledgeIngestWorker
$ingestRaw = Get-Content (Join-Path $apiKnowledge "KnowledgeIngestWorker.cs") -Raw
$m = [regex]::Match($ingestRaw, "(?ms)(public interface IKnowledgeProgressNotifier\s*\{.*?\n\})")
if ($m.Success) {
    Write-BizFile "Abstractions\IKnowledgeProgressNotifier.cs" $m.Value "CyberTranslator.Business.Knowledge.Abstractions"
}

Write-BizFile "Abstractions\IFfmpegPathProvider.cs" @"
public interface IFfmpegPathProvider
{
    string? FfmpegPath { get; }
}
"@ "CyberTranslator.Business.Knowledge.Abstractions"

# --- Model types from service files ---
$extraModels = @{
    'IDocumentParser.cs' = @('ParsedDocument')
    'LayoutOcrClient.cs' = @('LayoutOcrResult','LayoutOcrBlock')
    'KnowledgeExtractService.cs' = @('KnowledgeExtractResult')
    'KnowledgeQueryRefineService.cs' = @('KnowledgeRefinedQuery','KnowledgeCategoryHint')
    'KnowledgeGraphExtractService.cs' = @('GraphExtractPayload','GraphExtractEntity','GraphExtractRelation')
    'KnowledgeOntologyDefaults.cs' = @('OntologyTemplate')
    'KnowledgeVectorStore.cs' = @('KnowledgeVectorHit','KnowledgeQdrantPointPreview','KnowledgeQdrantCollectionStatus','KnowledgeVectorPayload')
    'ParsedAssetTree.cs' = @('ParsedAssetTree','ParsedAssetUnit','ParsedAssetBlock','BuiltKnowledgeChunk')
}

foreach ($kv in $extraModels.GetEnumerator()) {
    $src = Join-Path $apiKnowledge $kv.Key
    $raw = Get-Content $src -Raw
    foreach ($type in $kv.Value) {
        if ($type -match '^(ParsedAsset|BuiltKnowledge)') {
            $m = [regex]::Match($raw, "(?ms)(public sealed class $type\s*\{.*?\n\})")
        } else {
            $m = [regex]::Match($raw, "(?ms)(public sealed (?:record|class) $type\s*[\(\{].*?\);|public sealed (?:record|class) $type\s*\{.*?\n\})")
        }
        if ($m.Success) {
            Write-BizFile "Models\$type.cs" $m.Value "CyberTranslator.Business.Knowledge.Models"
        }
    }
}

# Fidelity nested records
$fidelityRaw = Get-Content (Join-Path $apiKnowledge "KnowledgeEvidenceFidelity.cs") -Raw
$m1 = [regex]::Match($fidelityRaw, '(?ms)(public sealed record FidelityResult\(.*?\);)')
$m2 = [regex]::Match($fidelityRaw, '(?ms)(public sealed record QuantFact\(.*?\);)')
if ($m1.Success) { Write-BizFile "Models\KnowledgeFidelityResult.cs" "public sealed record KnowledgeFidelityResult(string Answer, bool Patched, string? Detail);" "CyberTranslator.Business.Knowledge.Models" }
if ($m2.Success) { Write-BizFile "Models\KnowledgeQuantFact.cs" "public sealed record KnowledgeQuantFact(string Key, double Number, string Unit, string Raw);" "CyberTranslator.Business.Knowledge.Models" }

# --- Service implementations ---
$parserFiles = @('TextDocumentParser.cs','PdfDocumentParser.cs','HtmlDocumentParser.cs','ImageDocumentParser.cs','LegacyOfficeDocumentParser.cs','MediaDocumentParser.cs')
$parserSplit = @{
    'DocxDocumentParser.cs' = @('DocxDocumentParser','XlsxDocumentParser','PptxDocumentParser','OpenXmlHelpers')
}

# Simple service files (full copy minus interfaces/records moved)
$simpleServices = @(
    'DocumentParserRegistry.cs','KnowledgeChunker.cs','ParentChildChunkBuilder.cs',
    'KnowledgeQueryAnalyzer.cs','KnowledgeSectionHelper.cs','ThinkTagStreamParser.cs',
    'KnowledgeOntologyDefaults.cs','KnowledgeEvidenceFidelity.cs','KnowledgeFormulaFidelity.cs'
)

# Copy parsers
foreach ($f in $parserFiles) {
    $raw = Get-Content (Join-Path $apiKnowledge $f) -Raw
    Write-BizFile "Services\Parsers\$f" $raw "CyberTranslator.Business.Knowledge.Services.Parsers"
}

# Split Docx file
$docxRaw = Get-Content (Join-Path $apiKnowledge "DocxDocumentParser.cs") -Raw
foreach ($type in @('DocxDocumentParser','XlsxDocumentParser','PptxDocumentParser')) {
    $m = [regex]::Match($docxRaw, "(?ms)(///.*?\n)?public sealed class $type : IDocumentParser\s*\{.*?\n\})")
    if ($m.Success) {
        $body = "using System.Text;`nusing DocumentFormat.OpenXml.Packaging;`nusing DocumentFormat.OpenXml.Wordprocessing;`nusing DrawingText = DocumentFormat.OpenXml.Drawing.Text;`nusing CyberTranslator.Business.Knowledge.Abstractions;`nusing CyberTranslator.Business.Knowledge.Models;`n`n" + $m.Value
        Write-BizFile "Services\Parsers\$type.cs" $body "CyberTranslator.Business.Knowledge.Services.Parsers"
    }
}
$oxm = [regex]::Match($docxRaw, '(?ms)(internal static class OpenXmlHelpers\s*\{.*?\n\})')
if ($oxm.Success) {
    $body = "using System.Text;`nusing DocumentFormat.OpenXml.Packaging;`nusing DocumentFormat.OpenXml.Wordprocessing;`n`n" + ($oxm.Value -replace 'internal static','public static')
    Write-BizFile "Services\Parsers\OpenXmlHelpers.cs" $body "CyberTranslator.Business.Knowledge.Services.Parsers"
}

# Split DocumentParserRegistry / KnowledgeChunker
$dpr = Get-Content (Join-Path $apiKnowledge "DocumentParserRegistry.cs") -Raw
$m1 = [regex]::Match($dpr, '(?ms)(public sealed class DocumentParserRegistry\s*\{.*?\n\})')
$m2 = [regex]::Match($dpr, '(?ms)(public static class KnowledgeChunker\s*\{.*?\n\})')
if ($m1.Success) { Write-BizFile "Services\DocumentParserRegistry.cs" ("using CyberTranslator.Business.Knowledge.Abstractions;`n`n" + $m1.Value) "CyberTranslator.Business.Knowledge.Services" }
if ($m2.Success) { Write-BizFile "Services\KnowledgeChunker.cs" $m2.Value "CyberTranslator.Business.Knowledge.Services" }

# Split LayoutOcr, VectorStore, Neo4j, etc - implementation only
$splitImpl = @{
    'LayoutOcrClient.cs' = 'LayoutOcrClient'
    'MultimodalEmbedClient.cs' = 'MultimodalEmbedClient'
    'KnowledgeVectorStore.cs' = 'KnowledgeVectorStore'
    'Neo4jKnowledgeGraphStore.cs' = 'Neo4jKnowledgeGraphStore'
    'KnowledgeUrlFetcher.cs' = 'KnowledgeUrlFetcher'
    'KnowledgeModalityRouter.cs' = 'KnowledgeModalityRouter'
    'KnowledgeImageCaptionService.cs' = 'KnowledgeImageCaptionService'
    'KnowledgeExtractService.cs' = 'KnowledgeExtractService'
    'KnowledgeQueryRefineService.cs' = 'KnowledgeQueryRefineService'
    'KnowledgeGraphExtractService.cs' = 'KnowledgeGraphExtractService'
    'DocumentImageExtractor.cs' = 'DocumentImageExtractor'
}

foreach ($kv in $splitImpl.GetEnumerator()) {
    $raw = Get-Content (Join-Path $apiKnowledge $kv.Key) -Raw
    $m = [regex]::Match($raw, "(?ms)(public sealed class $($kv.Value)\s*:.*?\n\})")
    if ($m.Success) {
        Write-BizFile "Services\$($kv.Value).cs" $m.Value "CyberTranslator.Business.Knowledge.Services"
    }
}

# KnowledgeService partials
foreach ($f in @('KnowledgeService.cs','KnowledgeService.Chat.cs','KnowledgeService.Categories.cs','KnowledgeService.Qdrant.cs','KnowledgeService.Graph.cs')) {
    $raw = Get-Content (Join-Path $apiKnowledge $f) -Raw
    # Remove interface from main file
    if ($f -eq 'KnowledgeService.cs') {
        $raw = [regex]::Replace($raw, '(?ms)public interface IKnowledgeService\s*\{.*?\n\}\s*', '')
    }
    Write-BizFile "Services\$f" $raw "CyberTranslator.Business.Knowledge.Services"
}

# KnowledgeIngestWorker only (not notifier)
$ingestRaw = Get-Content (Join-Path $apiKnowledge "KnowledgeIngestWorker.cs") -Raw
$ingestRaw = [regex]::Replace($ingestRaw, '(?ms)public interface IKnowledgeProgressNotifier\s*\{.*?\n\}\s*', '')
$ingestRaw = [regex]::Replace($ingestRaw, '(?ms)public sealed class KnowledgeHubProgressNotifier\s*:.*?\n\}\s*', '')
Write-BizFile "Services\KnowledgeIngestWorker.cs" $ingestRaw "CyberTranslator.Business.Knowledge.Services"

# Static helpers
foreach ($f in @('ParentChildChunkBuilder.cs','KnowledgeQueryAnalyzer.cs','KnowledgeSectionHelper.cs','ThinkTagStreamParser.cs','KnowledgeOntologyDefaults.cs')) {
    $raw = Get-Content (Join-Path $apiKnowledge $f) -Raw
    if ($f -eq 'KnowledgeOntologyDefaults.cs') {
        $raw = [regex]::Replace($raw, '(?ms)public sealed record OntologyTemplate\s*\(.*?\);\s*', '')
    }
    Write-BizFile "Services\$f" $raw "CyberTranslator.Business.Knowledge.Services"
}

# Evidence fidelity - fix nested types
$fidPath = Join-Path $bizRoot "Services\KnowledgeEvidenceFidelity.cs"
if (Test-Path $fidPath) {
    $c = Get-Content $fidPath -Raw
    $c = $c -replace 'public sealed record FidelityResult', '// moved to Models'
    $c = $c -replace 'public sealed record QuantFact', '// moved to Models'
    $c = $c -replace 'FidelityResult', 'KnowledgeFidelityResult'
    $c = $c -replace 'QuantFact', 'KnowledgeQuantFact'
    $c = "using CyberTranslator.Business.Knowledge.Models;`n" + $c
    Set-Content $fidPath $c -Encoding UTF8
}

$formPath = Join-Path $bizRoot "Services\KnowledgeFormulaFidelity.cs"
if (-not (Test-Path $formPath)) {
    Write-BizFile "Services\KnowledgeFormulaFidelity.cs" @"
using CyberTranslator.Business.Knowledge.Models;

public static class KnowledgeFormulaFidelity
{
    public static bool EvidenceHasFormula(IEnumerable<string> evidenceTexts) =>
        KnowledgeEvidenceFidelity.EvidenceHasStructuredFacts(evidenceTexts);

    public static KnowledgeFidelityResult Enforce(string answer, IReadOnlyList<string> evidenceTexts) =>
        KnowledgeEvidenceFidelity.Enforce(answer, evidenceTexts);
}
"@ "CyberTranslator.Business.Knowledge.Services"
}

# --- Infrastructure entity split ---
$entityDir = Join-Path $infraRoot "Entities\Knowledge"
if (Test-Path $entityDir) { Remove-Item $entityDir -Recurse -Force }
New-Item -ItemType Directory -Path $entityDir -Force | Out-Null

$entityFiles = @(
    'KnowledgeEntities.cs',
    'KnowledgeGraphEntities.cs',
    'KnowledgeChatEntities.cs'
)
foreach ($ef in $entityFiles) {
    $raw = Get-Content (Join-Path $infraRoot "Entities\$ef") -Raw
    $matches = [regex]::Matches($raw, '(?ms)(\[SugarTable.*?\npublic sealed class (\w+)\s*\{.*?\n\})')
    foreach ($match in $matches) {
        $typeName = $match.Groups[2].Value
        $body = "using SqlSugar;`n`nnamespace CyberTranslator.Infrastructure.Entities;`n`n" + $match.Groups[1].Value
        Set-Content (Join-Path $entityDir "$typeName.cs") $body -Encoding UTF8
    }
    Remove-Item (Join-Path $infraRoot "Entities\$ef") -Force
}

Write-Host "Migration script completed."
