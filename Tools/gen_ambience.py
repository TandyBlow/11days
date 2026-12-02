"""只重建环境声：提升海浪/风声音量，生成鸟鸣循环。"""
import os
import sys
import wave

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import audio_gen as ag


def read_wav(path):
    with wave.open(path, "rb") as w:
        params = w.getparams()
        data = np.frombuffer(w.readframes(params.nframes), dtype="<i2")
        data = data.reshape(-1, 2).astype(np.float64) / 32768.0
        return data, params.framerate


def boost(name, target_db):
    path = os.path.join(ag.OUT_MUSIC, name + ".wav")
    data, sr = read_wav(path)
    ag.write_wav(path, ag.master_stereo(data, target_db), sr)


if __name__ == "__main__":
    boost("amb_sea", -6.0)
    boost("amb_wind", -6.0)
    birds = ag.render_amb_birds()
    ag.write_wav(os.path.join(ag.OUT_MUSIC, "amb_birds.wav"), birds, ag.SR_MUSIC)
