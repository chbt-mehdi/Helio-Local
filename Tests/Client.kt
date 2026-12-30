import com.google.zxing.*
import com.google.zxing.common.HybridBinarizer
import com.google.zxing.qrcode.QRCodeReader
import lan.helio.transfer
import java.net.*
fun main(args:Array<String>){
    val t=System.currentTimeMillis()-100000
    val ok="""[["HR",$t,70],["VFC",$t,44.5],["O2",$t,96],["NUIT",${t-28000000},$t]]"""
    for(i in 0..4){
        val result=runCatching{
            Socket().use{ transfer(it,InetAddress.getByName("127.0.0.1"),"127.0.0.1",
                if(i==0)"0".repeat(24) else args[0],if(i==1)"123456" else "012345",
                (if(i==2)"[]" else ok).toByteArray()) }
        }
        println("Test $i "+result)
        check(result.isSuccess==(i>=3))
    }
    val png=javax.imageio.ImageIO.read(java.io.File("test.png"))
    val w=png.width
    val y=png.getRGB(0,0,w,w,null,0,w).map{it.toByte()}.toByteArray()
    val qr=QRCodeReader().decode(BinaryBitmap(HybridBinarizer(PlanarYUVLuminanceSource(y,w,w,0,0,w,w,false)))).text.split('|')
    check(qr.size==4 && qr[0]=="HELIO2" && qr[1]=="192.0.2.42")
    var key=""
    for(i in 0..7){
        val secret=when(i){0,1->"P"+qr[3];2->"D"+"A".repeat(64);5,6->"W"+key;else->"D"+key}
        val result=runCatching{Socket().use{transfer(it,InetAddress.getByName("127.0.0.1"),"127.0.0.1",qr[2],secret,ok.toByteArray())}}
        if(i==0)key=result.getOrThrow()
        if(i==5)check(result.getOrThrow()=="SYNC")
        if(i==6)check(result.getOrThrow()=="WAIT")
        check(result.isSuccess==(i==0||i==3||i==4||i==5||i==6))
    }
}
