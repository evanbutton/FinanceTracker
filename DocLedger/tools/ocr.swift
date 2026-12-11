// Adds an invisible text layer to image-only PDFs using macOS's built-in OCR. Runs entirely on this Mac.
// Usage: swift ocr.swift statement.pdf [more.pdf ...]   ->   statement-ocr.pdf
import AppKit
import PDFKit
import Vision

func convert(_ input: URL) throws {
    guard let document = PDFDocument(url: input), !document.isLocked else {
        throw NSError(domain: "ocr", code: 1, userInfo: [NSLocalizedDescriptionKey: "can't open (missing or password-protected)"])
    }
    let output = input.deletingPathExtension().path + "-ocr.pdf"
    guard let pdf = CGContext(URL(fileURLWithPath: output) as CFURL, mediaBox: nil, nil) else {
        throw NSError(domain: "ocr", code: 2, userInfo: [NSLocalizedDescriptionKey: "can't write \(output)"])
    }

    for index in 0..<document.pageCount {
        guard let page = document.page(at: index) else { continue }
        var size = page.bounds(for: .mediaBox).size
        if page.rotation % 180 != 0 { size = CGSize(width: size.height, height: size.width) }

        // Render at 3x (about 216 dpi) so small digits are readable.
        let picture = page.thumbnail(of: CGSize(width: size.width * 3, height: size.height * 3), for: .mediaBox)
        guard let image = picture.cgImage(forProposedRect: nil, context: nil, hints: nil) else { continue }

        let request = VNRecognizeTextRequest()
        request.recognitionLevel = .accurate
        request.usesLanguageCorrection = false // don't "fix" numbers and names
        try VNImageRequestHandler(cgImage: image).perform([request])

        // Group pieces into visual rows, so a label and its amounts share one baseline.
        var rows: [[VNRecognizedTextObservation]] = []
        for item in (request.results ?? []).sorted(by: { $0.boundingBox.midY > $1.boundingBox.midY }) {
            if let first = rows.last?.first,
               abs(first.boundingBox.midY - item.boundingBox.midY) < first.boundingBox.height * 0.5 {
                rows[rows.count - 1].append(item)
            } else {
                rows.append([item])
            }
        }

        var box = CGRect(origin: .zero, size: size)
        pdf.beginPage(mediaBox: &box)
        pdf.draw(image, in: box)
        pdf.setTextDrawingMode(.invisible)

        for row in rows {
            let first = row[0].boundingBox
            let height = first.height * size.height
            let baseline = first.minY * size.height + height * 0.2
            let font = NSFont(name: "Helvetica", size: max(4, height * 0.8))!

            for item in row {
                guard let text = item.topCandidates(1).first?.string else { continue }
                let line = CTLineCreateWithAttributedString(
                    NSAttributedString(string: text, attributes: [.font: font]))
                let width = CTLineGetTypographicBounds(line, nil, nil, nil)
                if width <= 0 { continue }

                pdf.saveGState()
                pdf.translateBy(x: item.boundingBox.minX * size.width, y: baseline)
                pdf.scaleBy(x: item.boundingBox.width * size.width / width, y: 1)
                pdf.textMatrix = .identity
                pdf.textPosition = .zero
                CTLineDraw(line, pdf)
                pdf.restoreGState()
            }
        }
        pdf.endPage()
        print("  page \(index + 1): \(rows.count) lines of text")
    }
    pdf.closePDF()
    print("wrote \(output)")
}

let files = CommandLine.arguments.dropFirst()
if files.isEmpty { print("Usage: swift ocr.swift statement.pdf [more.pdf ...]") }
for path in files where !path.hasSuffix("-ocr.pdf") {
    print(path)
    do { try convert(URL(fileURLWithPath: path)) } catch { print("  skipped: \(error.localizedDescription)") }
}
