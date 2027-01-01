package com.quickbeam.app

import java.io.EOFException
import java.io.InputStream
import java.io.OutputStream
import java.nio.ByteBuffer
import java.nio.charset.StandardCharsets
import java.security.MessageDigest
import java.security.SecureRandom
import javax.crypto.Cipher
import javax.crypto.Mac
import javax.crypto.SecretKeyFactory
import javax.crypto.spec.GCMParameterSpec
import javax.crypto.spec.PBEKeySpec
import javax.crypto.spec.SecretKeySpec

object Crypto {
    private val rng = SecureRandom()

    fun randomBytes(count: Int): ByteArray {
        val buf = ByteArray(count)
        rng.nextBytes(buf)
        return buf
    }

    fun generatePin(): String {
        val value = rng.nextInt(1_000_000)
        return String.format("%06d", value)
    }

    fun toHex(bytes: ByteArray): String {
        val sb = StringBuilder(bytes.size * 2)
        for (b in bytes) sb.append(String.format("%02x", b))
        return sb.toString()
    }

    fun derivePinKey(pin: String, salt: ByteArray): ByteArray {
        val spec = PBEKeySpec(
            pin.trim().toCharArray(),
            salt,
            Protocol.PBKDF2_ITERATIONS,
            Protocol.KEY_SIZE * 8
        )
        val factory = SecretKeyFactory.getInstance("PBKDF2WithHmacSHA256")
        return factory.generateSecret(spec).encoded
    }

    fun computePairTag(pinKey: ByteArray, senderId: String, receiverNonce: String): ByteArray {
        val mac = Mac.getInstance("HmacSHA256")
        mac.init(SecretKeySpec(pinKey, "HmacSHA256"))
        return mac.doFinal("$senderId:$receiverNonce".toByteArray(StandardCharsets.UTF_8))
    }

    fun fixedTimeEquals(a: ByteArray, b: ByteArray): Boolean =
        MessageDigest.isEqual(a, b)

    /** Returns ciphertext || 16-byte GCM tag */
    fun encryptBytes(key: ByteArray, nonce: ByteArray, plaintext: ByteArray, aad: ByteArray): ByteArray {
        val cipher = Cipher.getInstance("AES/GCM/NoPadding")
        cipher.init(Cipher.ENCRYPT_MODE, SecretKeySpec(key, "AES"), GCMParameterSpec(Protocol.TAG_SIZE * 8, nonce))
        cipher.updateAAD(aad)
        return cipher.doFinal(plaintext)
    }

    /** Expects ciphertext || 16-byte GCM tag */
    fun decryptBytes(key: ByteArray, nonce: ByteArray, cipherWithTag: ByteArray, aad: ByteArray): ByteArray {
        val cipher = Cipher.getInstance("AES/GCM/NoPadding")
        cipher.init(Cipher.DECRYPT_MODE, SecretKeySpec(key, "AES"), GCMParameterSpec(Protocol.TAG_SIZE * 8, nonce))
        cipher.updateAAD(aad)
        return cipher.doFinal(cipherWithTag)
    }

    fun deriveChunkNonce(baseNonce: ByteArray, chunkIndex: Int): ByteArray {
        val out = baseNonce.copyOf(Protocol.NONCE_SIZE)
        val idxBytes = ByteBuffer.allocate(4).putInt(chunkIndex).array()
        for (i in 0 until 4) {
            out[Protocol.NONCE_SIZE - 4 + i] = (out[Protocol.NONCE_SIZE - 4 + i].toInt() xor idxBytes[i].toInt()).toByte()
        }
        return out
    }

    fun encryptStream(
        input: InputStream,
        output: OutputStream,
        key: ByteArray,
        baseNonce: ByteArray,
        senderId: String,
        onProgress: ((Long) -> Unit)? = null
    ) {
        val buf = ByteArray(Protocol.CHUNK_SIZE)
        val lenBuf = ByteArray(4)
        var chunkIndex = 0
        var sent = 0L

        while (true) {
            val read = readUpTo(input, buf)
            if (read == 0) break

            val nonce = deriveChunkNonce(baseNonce, chunkIndex)
            val aad = "$senderId:$chunkIndex".toByteArray(StandardCharsets.UTF_8)
            val plain = if (read == buf.size) buf else buf.copyOf(read)
            val encrypted = encryptBytes(key, nonce, plain, aad)

            ByteBuffer.wrap(lenBuf).putInt(read)
            output.write(lenBuf)
            output.write(encrypted)
            sent += read
            chunkIndex++
            onProgress?.invoke(sent)
        }

        // End-of-stream sentinel (uint32 0)
        ByteBuffer.wrap(lenBuf).putInt(0)
        output.write(lenBuf)
        output.flush()
    }

    fun decryptStream(
        input: InputStream,
        output: OutputStream,
        key: ByteArray,
        baseNonce: ByteArray,
        senderId: String,
        onProgress: ((Long) -> Unit)? = null
    ): Long {
        val lenBuf = ByteArray(4)
        var chunkIndex = 0
        var received = 0L

        while (true) {
            val got = readExactOrEof(input, lenBuf)
            if (got == 0) break
            if (got < 4) throw EOFException("Truncated chunk header")

            val plainLen = ByteBuffer.wrap(lenBuf).int
            if (plainLen == 0) break
            if (plainLen < 0 || plainLen > Protocol.CHUNK_SIZE) {
                throw SecurityException("Invalid chunk length: $plainLen")
            }

            val need = plainLen + Protocol.TAG_SIZE
            val cipherBuf = ByteArray(need)
            readExact(input, cipherBuf)

            val nonce = deriveChunkNonce(baseNonce, chunkIndex)
            val aad = "$senderId:$chunkIndex".toByteArray(StandardCharsets.UTF_8)
            val plain = decryptBytes(key, nonce, cipherBuf, aad)

            output.write(plain)
            received += plain.size
            chunkIndex++
            onProgress?.invoke(received)
        }

        output.flush()
        return received
    }

    private fun readUpTo(input: InputStream, buf: ByteArray): Int {
        var total = 0
        while (total < buf.size) {
            val n = input.read(buf, total, buf.size - total)
            if (n <= 0) break
            total += n
        }
        return total
    }

    private fun readExactOrEof(input: InputStream, buf: ByteArray): Int {
        var total = 0
        while (total < buf.size) {
            val n = input.read(buf, total, buf.size - total)
            if (n <= 0) return total
            total += n
        }
        return total
    }

    private fun readExact(input: InputStream, buf: ByteArray) {
        var total = 0
        while (total < buf.size) {
            val n = input.read(buf, total, buf.size - total)
            if (n <= 0) throw EOFException("Unexpected EOF in encrypted stream")
            total += n
        }
    }
}
