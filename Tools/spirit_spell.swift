// Adds the spell to the water spirit's clip and writes the game's copy.
//   swiftc -O Tools/spirit_spell.swift -o /tmp/spirit_spell && /tmp/spirit_spell
// In : Tools/video_sources/spirit_curse_source.mp4 (the plain animation, with its sound), Assets/fish1.png.
// Out: Assets/StreamingAssets/Video/spirit_curse.mp4 (H.264, which the web build needs; 6.2 s: the last picture is held
//      while the effects carry on under her words).
// The story it tells: a circle draws itself behind her while light gathers into the staff, the staff comes down
// (2.4 s), and out of it comes a golden soul shaped like a fish (the same gold the fish wears as it drops into the
// sea), which circles and then dives away. Places are in the source's pixels, 1280 x 720 from the top left; if a new
// animation moves the staff, change `orbKeys`.
import AVFoundation
import CoreGraphics
import ImageIO

let source = "Tools/video_sources/spirit_curse_source.mp4"
let output = CommandLine.arguments.count > 1 ? CommandLine.arguments[1] : "Assets/StreamingAssets/Video/spirit_curse.mp4"
let W = 1280, H = 720, LW = 640, LH = 360          // the effects are drawn at half size: 2-pixel art, like the game's
let FPS = 30, Length = 6.2
let Cast = 2.4, SoulLeaves = 5.45

struct V { var x: Double; var y: Double }
struct C { var r: Double; var g: Double; var b: Double }
let aqua = C(r: 0.45, g: 0.78, b: 1.0), pale = C(r: 0.85, g: 0.96, b: 1.0)
let gold = C(r: 1.0, g: 0.82, b: 0.38), orange = C(r: 1.0, g: 0.70, b: 0.16), goldPale = C(r: 1.0, g: 0.90, b: 0.55)

func clamp(_ v: Double, _ a: Double = 0, _ b: Double = 1) -> Double { min(b, max(a, v)) }
func smooth(_ a: Double, _ b: Double, _ v: Double) -> Double { let t = clamp((v - a) / (b - a)); return t * t * (3 - 2 * t) }
func mix(_ a: C, _ b: C, _ t: Double) -> C { C(r: a.r + (b.r - a.r) * t, g: a.g + (b.g - a.g) * t, b: a.b + (b.b - a.b) * t) }
func hash(_ i: Int, _ k: Int) -> Double { let s = sin(Double(i) * 127.1 + Double(k) * 311.7) * 43758.5453; return s - floor(s) }

// The orb in the head of the staff, as the animation moves it: from this second on, here.
let orbKeys: [(Double, Double)] = [(0, 235), (1.332, 239), (1.498, 181), (1.665, 175), (1.832, 185), (1.998, 189), (2.165, 305),
                                   (2.332, 340), (2.498, 333), (2.665, 321), (2.832, 313), (2.998, 312)]
func orb(_ t: Double) -> V { var y = orbKeys[0].1; for k in orbKeys where t >= k.0 { y = k.1 }; return V(x: t < 1.332 ? 814 : 810, y: y) }

// The pixels from a to b that are on the picture (none, if it is all outside).
func span(_ a: Double, _ b: Double, _ size: Int) -> Range<Int> {
    let from = max(0, Int(a.rounded(.down))), to = min(size, Int(b.rounded(.down)) + 1)
    return from..<max(from, to)
}

// A light layer: colours that add to the picture.
final class Layer {
    var p = [Float](repeating: 0, count: LW * LH * 3)
    func clear() { for i in 0..<p.count { p[i] = 0 } }
    func add(_ x: Int, _ y: Int, _ c: C, _ a: Double) {
        if x < 0 || y < 0 || x >= LW || y >= LH || a <= 0 { return }
        let i = (y * LW + x) * 3
        p[i] += Float(c.r * a); p[i + 1] += Float(c.g * a); p[i + 2] += Float(c.b * a)
    }
    // Everything below takes full-size places and sizes.
    func dot(_ at: V, _ radius: Double, _ c: C, _ a: Double) {
        let cx = at.x / 2, cy = at.y / 2, r = max(0.6, radius / 2)
        for y in Int(cy - r - 1)...Int(cy + r + 1) { for x in Int(cx - r - 1)...Int(cx + r + 1) {
            if hypot(Double(x) + 0.5 - cx, Double(y) + 0.5 - cy) <= r { add(x, y, c, a) } } }
    }
    func glow(_ at: V, _ radius: Double, _ c: C, _ a: Double) {
        let cx = at.x / 2, cy = at.y / 2, r = radius / 2
        if r < 1 || a <= 0 { return }
        for y in span(cy - r, cy + r, LH) { for x in span(cx - r, cx + r, LW) {
            let d = hypot(Double(x) + 0.5 - cx, Double(y) + 0.5 - cy) / r
            if d < 1 { add(x, y, c, a * pow(1 - d, 2.1)) } } }
    }
    func ring(_ at: V, _ radius: Double, _ thick: Double, _ c: C, _ a: Double, from: Double = 0, sweep: Double = .pi * 2) {
        let cx = at.x / 2, cy = at.y / 2, r = radius / 2, th = max(0.5, thick / 4)
        if a <= 0 || sweep <= 0 { return }
        for y in span(cy - r - th - 1, cy + r + th + 1, LH) {
            for x in span(cx - r - th - 1, cx + r + th + 1, LW) {
                let dx = Double(x) + 0.5 - cx, dy = Double(y) + 0.5 - cy
                if abs(hypot(dx, dy) - r) > th { continue }
                var ang = atan2(dy, dx) - from
                ang -= floor(ang / (.pi * 2)) * .pi * 2
                if ang <= sweep { add(x, y, c, a) } } }
    }
    func line(_ a0: V, _ a1: V, _ c: C, _ a: Double) {
        let steps = max(1, Int(max(abs(a1.x - a0.x), abs(a1.y - a0.y)) / 2))
        for i in 0...steps { let k = Double(i) / Double(steps)
            add(Int((a0.x + (a1.x - a0.x) * k) / 2), Int((a0.y + (a1.y - a0.y) * k) / 2), c, a) }
    }
}

// ------------------------------------------------------------------ the fish's shape, from its art
func loadRGBA(_ path: String) -> (Int, Int, [UInt8]) {
    let src = CGImageSourceCreateWithURL(URL(fileURLWithPath: path) as CFURL, nil)!
    let img = CGImageSourceCreateImageAtIndex(src, 0, nil)!
    var buf = [UInt8](repeating: 0, count: img.width * img.height * 4)
    buf.withUnsafeMutableBytes { raw in
        let ctx = CGContext(data: raw.baseAddress, width: img.width, height: img.height, bitsPerComponent: 8, bytesPerRow: img.width * 4,
                            space: CGColorSpaceCreateDeviceRGB(), bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
        ctx.draw(img, in: CGRect(x: 0, y: 0, width: img.width, height: img.height))
    }
    return (img.width, img.height, buf)
}
let (fw, fh, fishArt) = loadRGBA("Assets/fish1.png")
func fishAt(_ u: Double, _ v: Double) -> Bool {          // u, v in art pixels
    let x = Int(floor(u)), y = Int(floor(v))
    return x >= 0 && y >= 0 && x < fw && y < fh && fishArt[(y * fw + x) * 4 + 3] > 100
}
func lum(_ u: Double, _ v: Double) -> Double {
    let x = Int(floor(u)), y = Int(floor(v)), i = (y * fw + x) * 4
    return (Double(fishArt[i]) + Double(fishArt[i + 1]) + Double(fishArt[i + 2])) / 765
}

// The golden soul: `shape` 0 = a round light, 1 = a fish. Painted over the picture (not added), into `paint`.
final class Paint {
    var rgb = [Float](repeating: 0, count: LW * LH * 3), a = [Float](repeating: 0, count: LW * LH)
    func clear() { for i in 0..<a.count { a[i] = 0 } }
    func set(_ x: Int, _ y: Int, _ c: C, _ al: Double) {
        if x < 0 || y < 0 || x >= LW || y >= LH { return }
        let i = y * LW + x
        a[i] = Float(al); rgb[i * 3] = Float(c.r); rgb[i * 3 + 1] = Float(c.g); rgb[i * 3 + 2] = Float(c.b)
    }
    func soul(_ at: V, size: Double, shape: Double, facing: Double, tilt: Double, wag: Double) {
        let cx = at.x / 2, cy = at.y / 2
        let scale = 2.7 * size                                   // half-size pixels per art pixel
        let reach = Double(max(fw, fh)) * scale * 0.75 + 4
        func inside(_ px: Double, _ py: Double) -> (Bool, Double) {
            let dx = px - cx, dy = py - cy
            var u = (dx * cos(-tilt) - dy * sin(-tilt)) / scale * facing
            var v = (dx * sin(-tilt) + dy * cos(-tilt)) / scale
            let ball = hypot(u, v) <= 7.5
            v += sin(u * 0.32 + wag) * 0.9 * clamp(-u / 12)     // the tail swims
            u += Double(fw) / 2; v += Double(fh) / 2
            let fish = fishAt(u, v)
            if shape >= 1 { return (fish, fish ? lum(u, v) : 0) }
            if shape <= 0 { return (ball, 1) }
            // between the two: the ball's edge gives way to the fish's
            let k = hash(Int(floor(u * 1.7)), Int(floor(v * 1.7)))
            return (k < shape ? fish : ball, 0.85)
        }
        for y in Int(cy - reach)...Int(cy + reach) { for x in Int(cx - reach)...Int(cx + reach) {
            let px = Double(x) + 0.5, py = Double(y) + 0.5
            let (now, light) = inside(px, py)
            if now { set(x, y, mix(C(r: 1.0, g: 0.74, b: 0.30), C(r: 1.0, g: 0.95, b: 0.70), clamp((light - 0.45) * 2)), 0.96); continue }
            var edge = false
            for (ox, oy) in [(-2.0, 0.0), (2, 0), (0, -2), (0, 2), (-1.4, -1.4), (1.4, 1.4), (-1.4, 1.4), (1.4, -1.4)] where inside(px + ox, py + oy).0 { edge = true; break }
            if edge { set(x, y, orange, 1) } } }
    }
}

// Where the soul is.
func soulPlace(_ t: Double) -> (V, Double, Double, Double, Double) {   // place, size, shape, facing, tilt
    let home = V(x: 1078, y: 284)
    let born = t - (Cast + 0.08)
    let from = orb(Cast)
    if born < 0.75 {
        let k = smooth(0, 0.75, born)
        let mid = V(x: 1010, y: 150)
        let p = V(x: (1 - k) * (1 - k) * from.x + 2 * (1 - k) * k * mid.x + k * k * home.x,
                  y: (1 - k) * (1 - k) * from.y + 2 * (1 - k) * k * mid.y + k * k * home.y)
        return (p, 0.28 + 0.72 * k, smooth(0.35, 0.75, born), -1, 0.35 * (1 - k))
    }
    let a = born - 0.75
    let around = V(x: home.x + sin(a * 2.1) * 36, y: home.y + sin(a * 4.2) * 16)
    let facing = cos(a * 2.1) >= 0 ? 1.0 : -1.0
    if t < SoulLeaves { return (around, 1, 1, a < 0.12 ? -1 : facing, cos(a * 4.2) * 0.12 * facing) }
    let d = t - SoulLeaves
    let s0 = SoulLeaves - (Cast + 0.08) - 0.75
    let start = V(x: home.x + sin(s0 * 2.1) * 36, y: home.y + sin(s0 * 4.2) * 16)
    // up a little, then down and out of the picture
    return (V(x: start.x - 70 * d, y: start.y - 260 * d + 1500 * d * d), 1, 1, -1, -1.15 * smooth(0.1, 0.45, d))
}

// ------------------------------------------------------------------ one frame's effects
let behind = Layer(), front = Layer()
let paint = Paint()
let circle = V(x: 655, y: 362)

func effects(_ t: Double) {
    behind.clear(); front.clear(); paint.clear()
    let turned = smooth(Cast - 0.05, Cast + 0.35, t)            // aqua before the cast, gold after
    let flare = t < Cast ? 0 : exp(-(t - Cast) * 3.2)
    let charge = smooth(0.2, Cast, t)

    // a halo behind her
    behind.glow(circle, 430 + 40 * flare, mix(aqua, gold, turned * 0.6), 0.07 + 0.09 * charge + 0.3 * flare + 0.012 * sin(t * 5))

    // the circle, drawing itself
    let ink = mix(aqua, goldPale, turned)
    let a = smooth(0.15, 0.9, t) * (0.34 + 0.2 * charge * (1 - turned) + 0.55 * flare + 0.06 * turned)
    let sweep = smooth(0.2, 1.7, t) * .pi * 2
    let spin = t * 0.28 + smooth(1.4, Cast, t) * 0.5 + (t > Cast ? (1 - flare) * 0.7 : 0)
    let R = 318.0 + 14 * flare
    behind.ring(circle, R, 5, ink, a, from: -.pi / 2 + spin, sweep: sweep)
    behind.ring(circle, R - 34, 3, ink, a * 0.8, from: .pi / 2 - spin, sweep: sweep)
    behind.ring(circle, R + 20, 2, ink, a * 0.35)
    for i in 0..<28 {                                           // runes between the two rings
        if Double(i) / 28 > sweep / (.pi * 2) { continue }
        let ang = Double(i) / 28 * .pi * 2 + spin - .pi / 2
        let mid = V(x: circle.x + cos(ang) * (R - 17), y: circle.y + sin(ang) * (R - 17))
        for row in 0..<5 { for col in 0..<3 where hash(i * 17 + row, col + 3) > 0.52 || (col == 1 && row % 2 == 0) {
            let u = Double(col - 1) * 4, v = Double(row - 2) * 4
            let tx = -sin(ang), ty = cos(ang)
            behind.add(Int((mid.x + tx * u - cos(ang) * v) / 2), Int((mid.y + ty * u - sin(ang) * v) / 2), ink, a * 1.1) } }
    }
    for tri in 0..<2 {                                          // the star inside, turning the other way
        for i in 0..<3 {
            let a0 = Double(i) / 3 * .pi * 2 + Double(tri) * .pi / 3 - spin * 0.6 - .pi / 2
            let a1 = a0 + .pi * 2 / 3
            behind.line(V(x: circle.x + cos(a0) * (R - 36), y: circle.y + sin(a0) * (R - 36)),
                        V(x: circle.x + cos(a1) * (R - 36), y: circle.y + sin(a1) * (R - 36)), ink, a * 0.42 * smooth(0.9, 1.8, t))
        }
    }

    // a few bubbles going up behind her
    for i in 0..<34 {
        let speed = 40 + 70 * hash(i, 1)
        let y = 760 - (hash(i, 2) * 800 + t * speed * (1 + turned)).truncatingRemainder(dividingBy: 800)
        let x = hash(i, 3) * 1280 + sin(t * 1.7 + Double(i)) * 9
        let r = 3 + 8 * hash(i, 4) * hash(i, 5)
        behind.ring(V(x: x, y: y), r, 2, mix(pale, goldPale, turned * hash(i, 6)), 0.22 * smooth(0, 0.8, t))
    }

    // light spiralling into the staff
    let o = orb(t)
    for i in 0..<110 {
        let born = 0.25 + (Cast - 0.75) * sqrt(hash(i, 11)), life = 0.4 + 0.35 * hash(i, 12)
        let k = (t - born) / life
        if k < 0 || k >= 1 { continue }
        for trail in 0..<4 {
            let kk = k - Double(trail) * 0.035
            if kk < 0 { continue }
            let r = (90 + 200 * hash(i, 13)) * pow(1 - kk, 1.4)
            let ang = hash(i, 14) * .pi * 2 + kk * 3.4
            front.dot(V(x: o.x + cos(ang) * r, y: o.y + sin(ang) * r), 3 + 2 * hash(i, 15) - Double(trail) * 0.7, pale,
                      min(1, kk * 4) * (0.85 - Double(trail) * 0.2))
        }
    }
    // the orb itself
    let swell = t < Cast ? 26 + 66 * charge * charge : 52 + 190 * flare
    front.glow(o, swell * (1 + 0.07 * sin(t * 13)), mix(aqua, gold, turned), smooth(0.2, 0.8, t) * (0.45 + 0.35 * charge + 0.4 * flare))
    front.glow(o, swell * 0.4, pale, charge * (0.3 + 0.5 * flare))
    if t > 1.2 && t < Cast {                                    // rings drawing shut on it
        for i in 0..<3 {
            let k = ((t - 1.2) / 0.55 + Double(i) / 3).truncatingRemainder(dividingBy: 1)
            front.ring(o, 120 * (1 - k) + 16, 3, aqua, 0.5 * k * smooth(1.2, 1.6, t))
        }
    }

    // the staff comes down
    if t >= Cast {
        let d = t - Cast
        for i in 0..<2 {
            let k = (d - Double(i) * 0.13) / 0.65
            if k > 0 && k < 1 { front.ring(o, 24 + 760 * (1 - pow(1 - k, 2.4)), 15 * (1 - k) + 3, mix(pale, goldPale, k), 0.9 * pow(1 - k, 1.5)) }
        }
        if d < 0.45 {
            for i in 0..<26 {
                let ang = Double(i) / 26 * .pi * 2 + hash(i, 21) * 0.2
                let near = 30 + 620 * d + 40 * hash(i, 22), far = near + (50 + 130 * hash(i, 23)) * (1 - d / 0.45)
                front.line(V(x: o.x + cos(ang) * near, y: o.y + sin(ang) * near), V(x: o.x + cos(ang) * far, y: o.y + sin(ang) * far), pale, 1 - d / 0.45)
            }
        }
        for i in 0..<60 {                                       // sparks falling away
            let life = 0.5 + hash(i, 31) * 0.9, k = d / life
            if k >= 1 { continue }
            let ang = hash(i, 32) * .pi * 2, v = 120 + 380 * hash(i, 33)
            front.dot(V(x: o.x + cos(ang) * v * d * (1 - 0.4 * k), y: o.y + sin(ang) * v * d * (1 - 0.4 * k) + 120 * d * d), 4 - 2 * k,
                      mix(goldPale, orange, hash(i, 34)), 1 - k * k)
        }
    }

    // the golden soul
    if t >= Cast + 0.08 {
        let (p, size, shape, facing, tilt) = soulPlace(t)
        if p.y < 900 {
            front.glow(p, 190 * size, gold, 0.5 + 0.08 * sin(t * 2.4))
            paint.soul(p, size: size, shape: shape, facing: facing, tilt: tilt, wag: t * 11)
        }
        for i in 0..<150 {                                      // what it leaves behind it
            let born = Cast + 0.1 + Double(i) / 150 * (Length - Cast - 0.1)
            let k = (t - born) / 0.7
            if k < 0 || k >= 1 { continue }
            let (q, s, _, _, _) = soulPlace(born)
            front.dot(V(x: q.x + (hash(i, 41) - 0.5) * 90 * s, y: q.y + (hash(i, 42) - 0.5) * 60 * s - 26 * k), 4.5 * (1 - k) + 1,
                      mix(goldPale, orange, hash(i, 43)), 0.8 * (1 - k))
        }
        // a thread of light from the staff to it, for as long as it is being drawn out
        let held = (1 - smooth(Cast + 0.9, Cast + 1.6, t)) * smooth(Cast + 0.08, Cast + 0.2, t)
        if held > 0 {
            for i in 0..<46 {
                let k = Double(i) / 45
                let q = V(x: o.x + (p.x - o.x) * k, y: o.y + (p.y - o.y) * k + sin(k * 9 - t * 12) * 15 * sin(k * .pi))
                front.dot(q, 4, goldPale, held * 0.55)
            }
        }
    }
}

// ------------------------------------------------------------------ the picture and the light together
var composed = [Float](repeating: 0, count: W * H * 3)

func compose(_ t: Double, _ src: [UInt8]) {                     // src: BGRA
    for y in 0..<H {
        for x in 0..<W {
            let s = (y * W + x) * 4, d = (y * W + x) * 3, l = ((y / 2) * LW + x / 2), l3 = l * 3
            var r = Float(src[s + 2]) / 255, g = Float(src[s + 1]) / 255, b = Float(src[s]) / 255
            // How much of this pixel is her or the staff, not the plain navy behind.
            let off = abs(Double(r) - 0.07) + abs(Double(g) - 0.135) + abs(Double(b) - 0.205)
            let figure = Float(smooth(0.09, 0.24, off))
            let hide = 1 - figure * 0.94
            // light adds as "screen": it brightens without burning out
            r = 1 - (1 - r) * (1 - min(1, behind.p[l3] * hide)); g = 1 - (1 - g) * (1 - min(1, behind.p[l3 + 1] * hide)); b = 1 - (1 - b) * (1 - min(1, behind.p[l3 + 2] * hide))
            r = 1 - (1 - r) * (1 - min(1, front.p[l3])); g = 1 - (1 - g) * (1 - min(1, front.p[l3 + 1])); b = 1 - (1 - b) * (1 - min(1, front.p[l3 + 2]))
            let pa = paint.a[l]
            if pa > 0 { r += (paint.rgb[l3] - r) * pa; g += (paint.rgb[l3 + 1] - g) * pa; b += (paint.rgb[l3 + 2] - b) * pa }
            composed[d] = r; composed[d + 1] = g; composed[d + 2] = b
        }
    }
}

// The camera: a slow push in, a float, a jolt as the staff lands. Plus the flash.
func shoot(_ t: Double, into out: UnsafeMutablePointer<UInt8>, row: Int) {
    let zoom = 1.025 + 0.045 * smooth(0, Length, t) + (t >= Cast ? 0.035 * exp(-(t - Cast) * 5) : 0)
    let jolt = t >= Cast ? 9 * exp(-(t - Cast) * 8) : 0
    let shiftX = sin(t * 83) * jolt, shiftY = cos(t * 97) * jolt + sin(t * 1.9) * 3
    let flash = Float(t >= Cast ? 0.6 * clamp(1 - (t - Cast) / 0.28) : 0)
    for y in 0..<H {
        let sy = clamp((Double(y) - 360 - shiftY) / zoom + 360, 0, Double(H) - 1.001)
        let y0 = Int(sy), fy = Float(sy - Double(y0))
        for x in 0..<W {
            let sx = clamp((Double(x) - 640 - shiftX) / zoom + 640, 0, Double(W) - 1.001)
            let x0 = Int(sx), fx = Float(sx - Double(x0))
            let i = (y0 * W + x0) * 3, j = i + W * 3
            let o = y * row + x * 4
            for c in 0..<3 {
                let top = composed[i + c] * (1 - fx) + composed[i + 3 + c] * fx
                let bottom = composed[j + c] * (1 - fx) + composed[j + 3 + c] * fx
                var v = top * (1 - fy) + bottom * fy
                v += (Float([0.88, 0.96, 1.0][c]) - v) * flash
                out[o + 2 - c] = UInt8(max(0, min(255, v * 255 + 0.5)))
            }
            out[o + 3] = 255
        }
    }
}

// ------------------------------------------------------------------ read, draw, write
let asset = AVURLAsset(url: URL(fileURLWithPath: source))
let videoTrack = asset.tracks(withMediaType: .video)[0]
let reader = try! AVAssetReader(asset: asset)
let frames = AVAssetReaderTrackOutput(track: videoTrack, outputSettings: [kCVPixelBufferPixelFormatTypeKey as String: kCVPixelFormatType_32BGRA])
reader.add(frames)
var soundOutput: AVAssetReaderTrackOutput? = nil
var soundFormat: CMFormatDescription? = nil
if let track = asset.tracks(withMediaType: .audio).first {
    soundOutput = AVAssetReaderTrackOutput(track: track, outputSettings: nil)          // copied as it is
    soundFormat = (track.formatDescriptions.first as! CMFormatDescription)
    reader.add(soundOutput!)
}
reader.startReading()

var pictures: [(Double, [UInt8])] = []
while let sample = frames.copyNextSampleBuffer() {
    guard let buffer = CMSampleBufferGetImageBuffer(sample) else { continue }
    CVPixelBufferLockBaseAddress(buffer, .readOnly)
    precondition(CVPixelBufferGetWidth(buffer) == W && CVPixelBufferGetHeight(buffer) == H, "the source must be 1280 x 720")
    let row = CVPixelBufferGetBytesPerRow(buffer)
    let base = CVPixelBufferGetBaseAddress(buffer)!.assumingMemoryBound(to: UInt8.self)
    var copy = [UInt8](repeating: 0, count: W * H * 4)
    copy.withUnsafeMutableBufferPointer { to in for y in 0..<H { memcpy(to.baseAddress! + y * W * 4, base + y * row, W * 4) } }
    CVPixelBufferUnlockBaseAddress(buffer, .readOnly)
    pictures.append((CMTimeGetSeconds(CMSampleBufferGetPresentationTimeStamp(sample)), copy))
}
var sounds: [CMSampleBuffer] = []
while let sample = soundOutput?.copyNextSampleBuffer() { sounds.append(sample) }

let outURL = URL(fileURLWithPath: output)
let temp = outURL.deletingLastPathComponent().appendingPathComponent(".spirit_writing.mp4")
try? FileManager.default.removeItem(at: temp)
let writer = try! AVAssetWriter(outputURL: temp, fileType: .mp4)
writer.shouldOptimizeForNetworkUse = true
let videoIn = AVAssetWriterInput(mediaType: .video, outputSettings: [
    AVVideoCodecKey: AVVideoCodecType.h264, AVVideoWidthKey: W, AVVideoHeightKey: H,
    AVVideoCompressionPropertiesKey: [AVVideoAverageBitRateKey: 3_500_000, AVVideoMaxKeyFrameIntervalKey: 30,
                                      AVVideoProfileLevelKey: AVVideoProfileLevelH264MainAutoLevel]])
videoIn.expectsMediaDataInRealTime = false
let adaptor = AVAssetWriterInputPixelBufferAdaptor(assetWriterInput: videoIn, sourcePixelBufferAttributes: [
    kCVPixelBufferPixelFormatTypeKey as String: kCVPixelFormatType_32BGRA, kCVPixelBufferWidthKey as String: W, kCVPixelBufferHeightKey as String: H])
writer.add(videoIn)
var soundIn: AVAssetWriterInput? = nil
if let format = soundFormat {
    soundIn = AVAssetWriterInput(mediaType: .audio, outputSettings: nil, sourceFormatHint: format)
    soundIn!.expectsMediaDataInRealTime = false
    writer.add(soundIn!)
}
writer.startWriting()
writer.startSession(atSourceTime: .zero)

// sound and picture are fed from their own queues, so neither waits for the other
let done = DispatchGroup()
let total = Int(Length * Double(FPS))
var n = 0, current = 0
done.enter()
videoIn.requestMediaDataWhenReady(on: DispatchQueue(label: "picture")) {
    while videoIn.isReadyForMoreMediaData {
        if n >= total { videoIn.markAsFinished(); done.leave(); return }
        let t = Double(n) / Double(FPS)
        while current + 1 < pictures.count && pictures[current + 1].0 <= t + 0.001 { current += 1 }
        effects(t)
        compose(t, pictures[current].1)
        var buffer: CVPixelBuffer? = nil
        CVPixelBufferPoolCreatePixelBuffer(nil, adaptor.pixelBufferPool!, &buffer)
        CVPixelBufferLockBaseAddress(buffer!, [])
        shoot(t, into: CVPixelBufferGetBaseAddress(buffer!)!.assumingMemoryBound(to: UInt8.self), row: CVPixelBufferGetBytesPerRow(buffer!))
        CVPixelBufferUnlockBaseAddress(buffer!, [])
        adaptor.append(buffer!, withPresentationTime: CMTime(value: CMTimeValue(n), timescale: CMTimeScale(FPS)))
        n += 1
    }
}
if let input = soundIn {
    var s = 0
    done.enter()
    input.requestMediaDataWhenReady(on: DispatchQueue(label: "sound")) {
        while input.isReadyForMoreMediaData {
            if s >= sounds.count { input.markAsFinished(); done.leave(); return }
            input.append(sounds[s]); s += 1
        }
    }
}
done.wait()
let finished = DispatchSemaphore(value: 0)
writer.finishWriting { finished.signal() }
finished.wait()
if writer.status != .completed { print("failed: \(String(describing: writer.error))"); exit(1) }
_ = try! FileManager.default.replaceItemAt(outURL, withItemAt: temp)
print("wrote \(output): \(total) frames, \(sounds.count) sound buffers")
