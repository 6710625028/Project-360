package com.tu.vrcpr;

import android.content.ContentResolver;
import android.content.ContentValues;
import android.content.Context;
import android.media.Image;
import android.media.MediaCodec;
import android.media.MediaCodecInfo;
import android.media.MediaFormat;
import android.media.MediaMuxer;
import android.net.Uri;
import android.os.Environment;
import android.provider.MediaStore;
import android.util.Log;

import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.OutputStream;
import java.nio.ByteBuffer;
import java.util.concurrent.ArrayBlockingQueue;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.atomic.AtomicBoolean;

/**
 * Background hardware H.264 MP4 recorder for Unity VR frames (Android API 29+, PICO 4 compatible).
 * Uses MediaCodec COLOR_FormatYUV420Flexible + MediaMuxer and publishes finished videos via MediaStore.
 */
public final class VrMp4Recorder {
    private static final String TAG = "VrMp4Recorder";
    private static final String MIME_TYPE = "video/avc";

    private static final class FrameItem {
        final byte[] rgba;
        final long ptsUs;
        final boolean flipVertical;
        final boolean isEos;

        FrameItem(byte[] rgba, long ptsUs, boolean flipVertical, boolean isEos) {
            this.rgba = rgba;
            this.ptsUs = ptsUs;
            this.flipVertical = flipVertical;
            this.isEos = isEos;
        }
    }

    private MediaCodec codec;
    private MediaMuxer muxer;
    private int trackIndex = -1;
    private boolean muxerStarted = false;
    private int width;
    private int height;
    private String tempFilePath;

    private final AtomicBoolean running = new AtomicBoolean(false);
    private ArrayBlockingQueue<FrameItem> frameQueue;
    private Thread workerThread;
    private long lastPtsUs = -1L;

    public synchronized boolean start(String outputTempPath, int width, int height, int fps, int bitRate) {
        if (running.get()) {
            return false;
        }

        try {
            this.width = (width & ~1);
            this.height = (height & ~1);
            this.tempFilePath = outputTempPath;
            this.trackIndex = -1;
            this.muxerStarted = false;
            this.lastPtsUs = -1L;

            File outFile = new File(outputTempPath);
            File parent = outFile.getParentFile();
            if (parent != null && !parent.exists()) {
                parent.mkdirs();
            }
            if (outFile.exists()) {
                outFile.delete();
            }

            MediaFormat format = MediaFormat.createVideoFormat(MIME_TYPE, this.width, this.height);
            format.setInteger(MediaFormat.KEY_COLOR_FORMAT, MediaCodecInfo.CodecCapabilities.COLOR_FormatYUV420Flexible);
            format.setInteger(MediaFormat.KEY_BIT_RATE, bitRate);
            format.setInteger(MediaFormat.KEY_FRAME_RATE, fps);
            format.setInteger(MediaFormat.KEY_I_FRAME_INTERVAL, 1);

            codec = MediaCodec.createEncoderByType(MIME_TYPE);
            codec.configure(format, null, null, MediaCodec.CONFIGURE_FLAG_ENCODE);
            codec.start();

            muxer = new MediaMuxer(outputTempPath, MediaMuxer.OutputFormat.MUXER_OUTPUT_MPEG_4);
            frameQueue = new ArrayBlockingQueue<>(3);
            running.set(true);

            workerThread = new Thread(this::encodeLoop, "VrMp4Encoder");
            workerThread.setPriority(Thread.NORM_PRIORITY);
            workerThread.start();
            return true;
        } catch (Exception ex) {
            Log.e(TAG, "Failed to start VrMp4Recorder", ex);
            cleanupQuietly();
            return false;
        }
    }

    public boolean submitRgbaFrame(byte[] rgbaBytes, long ptsUs, boolean flipVertical) {
        if (!running.get() || rgbaBytes == null || frameQueue == null) {
            return false;
        }

        int expectedLen = width * height * 4;
        if (rgbaBytes.length < expectedLen) {
            return false;
        }

        long safePtsUs = ptsUs <= lastPtsUs ? lastPtsUs + 1000L : ptsUs;
        lastPtsUs = safePtsUs;

        byte[] copy = new byte[expectedLen];
        System.arraycopy(rgbaBytes, 0, copy, 0, expectedLen);
        return frameQueue.offer(new FrameItem(copy, safePtsUs, flipVertical, false));
    }

    public synchronized String stopAndSave(Context context, String displayName, String gallerySubfolder, String fallbackPath) {
        if (!running.get() && codec == null) {
            return null;
        }

        running.set(false);
        if (frameQueue != null) {
            long eosPts = Math.max(0L, lastPtsUs + 33_000L);
            while (!frameQueue.offer(new FrameItem(null, eosPts, false, true))) {
                frameQueue.poll();
            }
        }

        if (workerThread != null) {
            try {
                workerThread.join(4000);
            } catch (InterruptedException ignored) {
                Thread.currentThread().interrupt();
            }
            workerThread = null;
        }

        boolean hadVideo = muxerStarted;
        cleanupQuietly();

        if (!hadVideo || tempFilePath == null) {
            return null;
        }

        File tempFile = new File(tempFilePath);
        if (!tempFile.exists() || tempFile.length() == 0) {
            return null;
        }

        String savedFallback = copyToFallback(tempFile, fallbackPath);
        String savedGallery = context != null ? saveToMediaStore(context, tempFile, displayName, gallerySubfolder) : null;

        tempFile.delete();
        return savedGallery != null ? savedGallery : savedFallback;
    }

    private void encodeLoop() {
        while (running.get() || (frameQueue != null && !frameQueue.isEmpty())) {
            try {
                FrameItem item = frameQueue.poll(50, TimeUnit.MILLISECONDS);
                if (item == null) {
                    drainEncoder(false);
                    continue;
                }

                int inputIndex = codec.dequeueInputBuffer(25_000);
                if (inputIndex < 0) {
                    drainEncoder(false);
                    inputIndex = codec.dequeueInputBuffer(25_000);
                }

                if (inputIndex >= 0) {
                    if (item.isEos) {
                        codec.queueInputBuffer(inputIndex, 0, 0, item.ptsUs, MediaCodec.BUFFER_FLAG_END_OF_STREAM);
                        drainEncoder(true);
                        break;
                    }

                    ByteBuffer inputBuf = codec.getInputBuffer(inputIndex);
                    int submitSize = inputBuf != null ? inputBuf.capacity() : (width * height * 3) / 2;
                    Image image = codec.getInputImage(inputIndex);
                    if (image != null) {
                        writeRgbaToYuvImage(item.rgba, width, height, item.flipVertical, image);
                        image.close();
                        codec.queueInputBuffer(inputIndex, 0, submitSize, item.ptsUs, 0);
                    } else {
                        codec.queueInputBuffer(inputIndex, 0, 0, item.ptsUs, 0);
                    }
                }

                drainEncoder(false);
            } catch (Exception ex) {
                Log.e(TAG, "Error in encodeLoop", ex);
                break;
            }
        }
    }

    private void drainEncoder(boolean waitForEos) {
        MediaCodec.BufferInfo bufferInfo = new MediaCodec.BufferInfo();
        long deadlineMs = System.currentTimeMillis() + 2000L;

        while (true) {
            int outputIndex = codec.dequeueOutputBuffer(bufferInfo, waitForEos ? 10_000L : 0L);
            if (outputIndex == MediaCodec.INFO_TRY_AGAIN_LATER) {
                if (!waitForEos || System.currentTimeMillis() > deadlineMs) {
                    break;
                }
            } else if (outputIndex == MediaCodec.INFO_OUTPUT_FORMAT_CHANGED) {
                if (!muxerStarted) {
                    MediaFormat outFormat = codec.getOutputFormat();
                    trackIndex = muxer.addTrack(outFormat);
                    muxer.start();
                    muxerStarted = true;
                }
            } else if (outputIndex >= 0) {
                ByteBuffer encoded = codec.getOutputBuffer(outputIndex);
                if (encoded != null && (bufferInfo.flags & MediaCodec.BUFFER_FLAG_CODEC_CONFIG) == 0 && bufferInfo.size > 0 && muxerStarted) {
                    encoded.position(bufferInfo.offset);
                    encoded.limit(bufferInfo.offset + bufferInfo.size);
                    muxer.writeSampleData(trackIndex, encoded, bufferInfo);
                }
                codec.releaseOutputBuffer(outputIndex, false);

                if ((bufferInfo.flags & MediaCodec.BUFFER_FLAG_END_OF_STREAM) != 0) {
                    break;
                }
            }
        }
    }

    private static void writeRgbaToYuvImage(byte[] rgba, int width, int height, boolean flipVertical, Image image) {
        Image.Plane[] planes = image.getPlanes();
        ByteBuffer yBuf = planes[0].getBuffer();
        ByteBuffer uBuf = planes[1].getBuffer();
        ByteBuffer vBuf = planes[2].getBuffer();

        int yRowStride = planes[0].getRowStride();
        int yPixStride = planes[0].getPixelStride();
        int uRowStride = planes[1].getRowStride();
        int uPixStride = planes[1].getPixelStride();
        int vRowStride = planes[2].getRowStride();
        int vPixStride = planes[2].getPixelStride();

        for (int y = 0; y < height; y++) {
            int srcY = flipVertical ? (height - 1 - y) : y;
            int srcRow = srcY * width * 4;
            int yOutRow = y * yRowStride;
            boolean sampleChromaRow = (y & 1) == 0;
            int uvY = y >> 1;

            for (int x = 0; x < width; x++) {
                int i = srcRow + (x << 2);
                int r = rgba[i] & 0xFF;
                int g = rgba[i + 1] & 0xFF;
                int b = rgba[i + 2] & 0xFF;

                int yVal = ((66 * r + 129 * g + 25 * b + 128) >> 8) + 16;
                if (yVal < 0) yVal = 0;
                else if (yVal > 255) yVal = 255;
                yBuf.put(yOutRow + x * yPixStride, (byte) yVal);

                if (sampleChromaRow && (x & 1) == 0) {
                    int uvX = x >> 1;
                    int uVal = ((-38 * r - 74 * g + 112 * b + 128) >> 8) + 128;
                    int vVal = ((112 * r - 94 * g - 18 * b + 128) >> 8) + 128;
                    if (uVal < 0) uVal = 0;
                    else if (uVal > 255) uVal = 255;
                    if (vVal < 0) vVal = 0;
                    else if (vVal > 255) vVal = 255;

                    uBuf.put(uvY * uRowStride + uvX * uPixStride, (byte) uVal);
                    vBuf.put(uvY * vRowStride + uvX * vPixStride, (byte) vVal);
                }
            }
        }
    }

    private static String copyToFallback(File srcFile, String fallbackPath) {
        if (fallbackPath == null || fallbackPath.isEmpty()) {
            return null;
        }
        try {
            File dst = new File(fallbackPath);
            File parent = dst.getParentFile();
            if (parent != null && !parent.exists()) {
                parent.mkdirs();
            }
            try (FileInputStream in = new FileInputStream(srcFile);
                 FileOutputStream out = new FileOutputStream(dst)) {
                byte[] buf = new byte[16384];
                int read;
                while ((read = in.read(buf)) != -1) {
                    out.write(buf, 0, read);
                }
                out.flush();
            }
            return fallbackPath;
        } catch (Exception ex) {
            Log.w(TAG, "Failed fallback copy", ex);
            return null;
        }
    }

    private static String saveToMediaStore(Context context, File srcFile, String displayName, String subfolder) {
        try {
            ContentResolver resolver = context.getContentResolver();
            String relativePath = Environment.DIRECTORY_MOVIES + "/" + subfolder;

            ContentValues values = new ContentValues();
            values.put(MediaStore.MediaColumns.DISPLAY_NAME, displayName);
            values.put(MediaStore.MediaColumns.MIME_TYPE, "video/mp4");
            values.put(MediaStore.MediaColumns.RELATIVE_PATH, relativePath);
            values.put(MediaStore.MediaColumns.IS_PENDING, 1);

            Uri itemUri = resolver.insert(MediaStore.Video.Media.EXTERNAL_CONTENT_URI, values);
            if (itemUri == null) {
                return null;
            }

            try (FileInputStream in = new FileInputStream(srcFile);
                 OutputStream out = resolver.openOutputStream(itemUri)) {
                if (out == null) {
                    return null;
                }
                byte[] buf = new byte[16384];
                int read;
                while ((read = in.read(buf)) != -1) {
                    out.write(buf, 0, read);
                }
                out.flush();
            }

            ContentValues doneValues = new ContentValues();
            doneValues.put(MediaStore.MediaColumns.IS_PENDING, 0);
            resolver.update(itemUri, doneValues, null, null);
            return relativePath + "/" + displayName;
        } catch (Exception ex) {
            Log.w(TAG, "MediaStore video insert failed", ex);
            return null;
        }
    }

    private void cleanupQuietly() {
        if (muxer != null) {
            try {
                if (muxerStarted) {
                    muxer.stop();
                }
            } catch (Exception ignored) {
            }
            try {
                muxer.release();
            } catch (Exception ignored) {
            }
            muxer = null;
        }
        muxerStarted = false;
        trackIndex = -1;

        if (codec != null) {
            try {
                codec.stop();
            } catch (Exception ignored) {
            }
            try {
                codec.release();
            } catch (Exception ignored) {
            }
            codec = null;
        }
        frameQueue = null;
    }
}
