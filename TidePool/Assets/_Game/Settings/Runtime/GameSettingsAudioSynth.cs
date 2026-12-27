using System;
using UnityEngine;

//程序合成泳池环境底音和设置按钮音效
namespace TidePool.Settings
{
    internal static class GameSettingsAudioSynth
    {
        private const int SampleRate = 24000;

        //生成 12 秒的立体声环境底音
        internal static AudioClip CreateAmbience()
        {
            const int seconds = 12;
            const int channels = 2;
            int frames = SampleRate * seconds;
            var samples = new float[frames * channels];
            for (int i = 0; i < frames; i++)
            {
                //将整段音频映射到一个周期，让底音音量缓慢起伏
                double position = i * (2.0 * Math.PI / frames);
                double slowBreath = 0.72 + 0.12 * Math.Cos(position) + 0.08 * Math.Sin(3 * position);
                //叠加几种低频正弦波，形成泳池的嗡鸣底音
                double poolHum = 0.055 * Math.Sin(456 * position)
                    + 0.024 * Math.Sin(684 * position + 0.3 * Math.Sin(position))
                    + 0.018 * Math.Sin(912 * position + 0.8)
                    + 0.009 * Math.Sin(1368 * position);
                //将微弱的高频成分以相反极性混入左右声道
                double shimmer = 0.005 * Math.Sin(2279 * position + Math.Sin(5 * position));
                samples[2 * i] = (float)(slowBreath * poolHum + shimmer);
                samples[2 * i + 1] = (float)(slowBreath * poolHum - shimmer);
            }

            //把左右声道的采样数据写入 Unity 音频片段
            var ambience = AudioClip.Create("TidePool room tone", frames, channels, SampleRate, false);
            ambience.SetData(samples, 0);
            return ambience;
        }

        //生成 0.1 秒的单声道金属按钮音效
        internal static AudioClip CreateClick()
        {
            const int frames = SampleRate / 10;
            var samples = new float[frames];
            for (int i = 0; i < frames; i++)
            {
                double seconds = (double)i / SampleRate;
                //用快速起音和衰减模拟短促的开关动作
                double envelope = (1 - Math.Exp(-1800 * seconds)) * Math.Exp(-66 * seconds);
                //叠加三个频率，让按钮声带一点金属共鸣
                double tone = Math.Sin(2 * Math.PI * 880 * seconds)
                    + 0.7 * Math.Sin(2 * Math.PI * 1730 * seconds)
                    + 0.3 * Math.Sin(2 * Math.PI * 2944 * seconds);
                samples[i] = (float)(0.13 * tone * envelope);
            }

            var click = AudioClip.Create("TidePool metal switch", frames, 1, SampleRate, false);
            click.SetData(samples, 0);
            return click;
        }
    }
}