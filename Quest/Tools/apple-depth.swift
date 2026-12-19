import AVFoundation
import CoreImage
import ImageIO
import Foundation

func fail(_ message: String) -> Never {
    FileHandle.standardError.write(Data((message+"\n").utf8))
    exit(1)
}
guard CommandLine.arguments.count == 3 else { fail("swift Tools/apple-depth.swift input.HEIC output.jpg") }
let source = URL(fileURLWithPath:CommandLine.arguments[1])
let dest = URL(fileURLWithPath:CommandLine.arguments[2])
guard let src = CGImageSourceCreateWithURL(source as CFURL,nil),
      let aux = (CGImageSourceCopyAuxiliaryDataInfoAtIndex(src,0,kCGImageAuxiliaryDataTypeDisparity)
          ?? CGImageSourceCopyAuxiliaryDataInfoAtIndex(src,0,kCGImageAuxiliaryDataTypeDepth)) as? [AnyHashable:Any],
      let image = CIImage(contentsOf:source,options:[.applyOrientationProperty:true])
else { fail("No Apple depth data. Use the original portrait photo.") }
let props = CGImageSourceCopyPropertiesAtIndex(src,0,nil) as? [CFString:Any]
let orientation = CGImagePropertyOrientation(rawValue:props?[kCGImagePropertyOrientation] as? UInt32 ?? 1) ?? .up
let buffer = try AVDepthData(fromDictionaryRepresentation:aux).applyingExifOrientation(orientation)
    .converting(toDepthDataType:kCVPixelFormatType_DisparityFloat32).depthDataMap
let w = CVPixelBufferGetWidth(buffer), h = CVPixelBufferGetHeight(buffer)
guard max(w,h)<=2048, CVPixelBufferLockBaseAddress(buffer,.readOnly)==kCVReturnSuccess else { fail("Unsupported depth size") }
defer { CVPixelBufferUnlockBaseAddress(buffer,.readOnly) }
var values = [Float]()
for y in 0..<h {
    let ptr = CVPixelBufferGetBaseAddress(buffer)!.advanced(by:y*CVPixelBufferGetBytesPerRow(buffer)).assumingMemoryBound(to:Float.self)
    values.append(contentsOf:UnsafeBufferPointer(start:ptr,count:w))
}
let valid = values.filter{$0.isFinite && $0>0}.sorted()
guard valid.count>100 else { fail("Invalid depth") }
let low=valid[valid.count/100], high=valid[valid.count*99/100]
guard high>low else { fail("Flat depth") }
let scale = min(1,2048/max(image.extent.width,image.extent.height))
guard var data = CIContext().jpegRepresentation(of:image.transformed(by:CGAffineTransform(scaleX:scale,y:scale)),
    colorSpace:CGColorSpace(name:CGColorSpace.sRGB)!,options:[:]) else { fail("JPEG encoding failed") }
for d in values {
    data.append(d.isFinite ? UInt8(min(255,max(0,255*((d-low)/(high-low))))) : 0)
}
for v in [0x31445050,w,h] {
    withUnsafeBytes(of:UInt32(v).littleEndian) { data.append(contentsOf:$0) }
}
try data.write(to:dest,options:.withoutOverwriting)
