package lan.helio
import java.io.*
import java.net.*
import java.security.MessageDigest
import java.security.cert.X509Certificate
import javax.net.ssl.*

fun transfer(s:Socket,addr:InetAddress,host:String,pin:String,otp:String,body:ByteArray, step:(String)->Unit={}):String{
        val expected=pin.chunked(2).map{it.toInt(16).toByte()}.toByteArray()
        val trust=object:X509TrustManager{
            override fun getAcceptedIssuers()=emptyArray<X509Certificate>()
            override fun checkClientTrusted(c:Array<X509Certificate>,a:String){throw java.security.cert.CertificateException()}
            override fun checkServerTrusted(c:Array<X509Certificate>,a:String){
                val cert=c.first();cert.checkValidity()
                val hash=MessageDigest.getInstance("SHA-256").digest(cert.encoded)
                if(!MessageDigest.isEqual(hash.copyOf(expected.size),expected))throw java.security.cert.CertificateException()
            }
        }
        val ctx=SSLContext.getInstance("TLS").apply{init(null,arrayOf(trust),null)}
            step("Connexion au PC • vérifie que la réception est ouverte")
            s.connect(InetSocketAddress(addr,47651),5000)
            step("Vérification du certificat TLS")
            (ctx.socketFactory.createSocket(s,host,47651,true) as SSLSocket).use { tls->
                tls.enabledProtocols=arrayOf("TLSv1.3");tls.soTimeout=15000;tls.startHandshake()
                val tx=DataOutputStream(tls.outputStream)
                step("Validation du code")
                tx.writeBytes(otp);tx.flush()
                if(otp.startsWith("W")){
                    return when(tls.inputStream.read()){3->"SYNC";4->"WAIT";else->throw IOException()}
                }
                if(otp.startsWith("P")){
                    val fresh=ByteArray(64);DataInputStream(tls.inputStream).readFully(fresh)
                    return String(fresh,Charsets.US_ASCII).also{require(it.matches(Regex("[0-9A-F]{64}")))}
                }
                require(tls.inputStream.read()==1){"Code refusé. Relance la réception."}
                step("Envoi et attente de confirmation")
                tx.writeInt(body.size);tx.write(body);tx.flush()
                if(tls.inputStream.read()!=2)throw IOException()
                return "OK"
            }
 }
