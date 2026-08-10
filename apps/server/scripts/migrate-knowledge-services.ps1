$ErrorActionPreference = "Stop"
$root = "f:\cursorProject\90\apps\server"
$apiKnowledge = Join-Path $root "CyberTranslator.Api\Services\Knowledge"
$bizRoot = Join-Path $root "src\CyberTranslator.Business.Knowledge"

function Transform-Content([string]$content) {
    $content = $content -replace 'using CyberTranslator\.Api\.Options;', 'using CyberTranslator.Business.Knowledge.Options;'
    $content = $content -replace 'using CyberTranslator\.Api\.Models;', 'using CyberTranslator.Business.Knowledge.Models;'
    $content = $content -replace 'using CyberTranslator\.Api\.Infrastructure\.Entities;', 'using CyberTranslator.Infrastructure.Entities;'
    $content = $content -replace 'using CyberTranslator\.Api\.Infrastructure\.Persistence;', 'using CyberTranslator.Infrastructure.Persistence;'
    $content = $content -replace 'using CyberTranslator\.Api\.Infrastructure\.Abstractions;', 'using CyberTranslator.Infrastructure.Abstractions;'
    $content = $content -replace 'using CyberTranslator\.Api\.Services\.Music;', 'using CyberTranslator.Core.Media;'
    $content = $content -replace 'using CyberTranslator\.Api\.Services;', 'using CyberTranslator.Core.Llm;'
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
    if ($content -match '\bIDocumentParser\b|\bParsedDocument\b' -and $content -notmatch 'using CyberTranslator\.Business\.Knowledge\.Abstractions') {
        $content = "using CyberTranslator.Business.Knowledge.Abstractions;`n" + $content
    }
    if ($content -match '\bKnowledgeOptions\b|\bKnowledgeGraphOptions\b|\bKnowledgeImageCaptionOptions\b|\bKnowledgeAliyunOcrOptions\b|\bKnowledgeMultimodalEmbedOptions\b' -and $content -notmatch 'using CyberTranslator\.Business\.Knowledge\.Options') {
        $content = "using CyberTranslator.Business.Knowledge.Options;`n" + $content
    }
    if ($content -match '\bKnowledge\w+(Item|Request|Result|Summary|Hint|Payload|Hit|Block|Unit|Tree|Chunk|Turn|Citation|Step|Entity|Relation|Fact|Status)\b' -and $content -notmatch 'using CyberTranslator\.Business\.Knowledge\.Models') {
        $content = "using CyberTranslator.Business.Knowledge.Models;`n" + $content
    }
    return $content
}

function Write-BizFile($relPath, $content, $ns) {
    $content = Transform-Content $content
    if ($content -notmatch 'namespace ') {
        $content = "namespace $ns;`n`n" + $content
    } else {
        $content = $content -replace 'namespace CyberTranslator\.Api\.Services\.Knowledge;', "namespace $ns;"
        $content = $content -replace 'namespace CyberTranslator\.Api\.Services;', 'namespace CyberTranslator.Core.Llm;'
    }
    $full = Join-Path $bizRoot $relPath
    $dir = Split-Path $full -Parent
    if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }
    Set-Content -Path $full -Value $content -Encoding UTF8
}

# Docx split
$docxRaw = Get-Content (Join-Path $apiKnowledge "DocxDocumentParser.cs") -Raw
foreach ($type in @('DocxDocumentParser','XlsxDocumentParser','PptxDocumentParser')) {
    $m = [regex]::Match($docxRaw, "(?ms)(///.*?\n)?public sealed class $type : IDocumentParser\s*\{.*?\n\}")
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

$dpr = Get-Content (Join-Path $apiKnowledge "DocumentParserRegistry.cs") -Raw
$m1 = [regex]::Match($dpr, '(?ms)(public sealed class DocumentParserRegistry\s*\{.*?\n\})')
$m2 = [regex]::Match($dpr, '(?ms)(public static class KnowledgeChunker\s*\{.*?\n\})')
if ($m1.Success) { Write-BizFile "Services\DocumentParserRegistry.cs" ("using CyberTranslator.Business.Knowledge.Abstractions;`n`n" + $m1.Value) "CyberTranslator.Business.Knowledge.Services" }
if ($m2.Success) { Write-BizFile "Services\KnowledgeChunker.cs" $m2.Value "CyberTranslator.Business.Knowledge.Services" }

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
    $m = [regex]::Match($raw, "(?ms)(public sealed class $($kv.Value)\s*:.*?\n\}")
    if ($m.Success) { Write-BizFile "Services\$($kv.Value).cs" $m.Value "CyberTranslator.Business.Knowledge.Services" }
}

foreach ($f in @('KnowledgeService.cs','KnowledgeService.Chat.cs','KnowledgeService.Categories.cs','KnowledgeService.Qdrant.cs','KnowledgeService.Graph.cs')) {
    $raw = Get-Content (Join-Path $apiKnowledge $f) -Raw
    if ($f -eq 'KnowledgeService.cs') {
        $raw = [regex]::Replace($raw, '(?ms)public interface IKnowledgeService\s*\{.*?\n\}\s*', '')
    }
    Write-BizFile "Services\$f" $raw "CyberTranslator.Business.Knowledge.Services"
}

$ingestRaw = Get-Content (Join-Path $apiKnowledge "KnowledgeIngestWorker.cs") -Raw
$ingestRaw = [regex]::Replace($ingestRaw, '(?ms)public interface IKnowledgeProgressNotifier\s*\{.*?\n\}\s*', '')
$ingestRaw = [regex]::Replace($ingestRaw, '(?ms)public sealed class KnowledgeHubProgressNotifier\s*:.*?\n\}\s*', '')
Write-BizFile "Services\KnowledgeIngestWorker.cs" $ingestRaw "CyberTranslator.Business.Knowledge.Services"

foreach ($f in @('ParentChildChunkBuilder.cs','KnowledgeQueryAnalyzer.cs','KnowledgeSectionHelper.cs','ThinkTagStreamParser.cs','KnowledgeOntologyDefaults.cs','KnowledgeEvidenceFidelity.cs')) {
    $raw = Get-Content (Join-Path $apiKnowledge $f) -Raw
    if ($f -eq 'KnowledgeOntologyDefaults.cs') {
        $raw = [regex]::Replace($raw, '(?ms)public sealed record OntologyTemplate\s*\(.*?\);\s*', '')
    }
    Write-BizFile "Services\$f" $raw "CyberTranslator.Business.Knowledge.Services"
}

$fidPath = Join-Path $bizRoot "Services\KnowledgeEvidenceFidelity.cs"
if (Test-Path $fidPath) {
    $c = Get-Content $fidPath -Raw
    $c = $c -replace '(?ms)public sealed record FidelityResult\(.*?\);\s*', ''
    $c = $c -replace '(?ms)public sealed record QuantFact\(.*?\);\s*', ''
    $c = $c -replace '\bFidelityResult\b', 'KnowledgeFidelityResult'
    $c = $c -replace '\bQuantFact\b', 'KnowledgeQuantFact'
    if ($c -notmatch 'using CyberTranslator\.Business\.Knowledge\.Models') { $c = "using CyberTranslator.Business.Knowledge.Models;`n" + $c }
    Set-Content $fidPath $c -Encoding UTF8
}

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

Write-Host "Service migration completed."
