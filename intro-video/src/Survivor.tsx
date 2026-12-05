import {AbsoluteFill, interpolate, useCurrentFrame} from 'remotion';
import {Art} from './Art';
import timing from './timing.json';
import captions from './captions.json';
import {Subtitles} from './Subtitles';
export const Survivor = () => {
  const frame = useCurrentFrame();
  return <AbsoluteFill>
    <Art panel="wizard" progress={frame / timing.wizard} />
    <AbsoluteFill style={{background: 'linear-gradient(90deg, rgba(17,9,1,.55), transparent 82%)', opacity: interpolate(frame, [15, 220], [0, .85], {extrapolateLeft: 'clamp', extrapolateRight: 'clamp'})}} />
    <Subtitles captions={captions[3]} />
    <AbsoluteFill style={{backgroundColor: '#090909', opacity: interpolate(frame, [timing.wizard - 68, timing.wizard - 10], [0, 1], {extrapolateLeft: 'clamp', extrapolateRight: 'clamp'})}} />
  </AbsoluteFill>;
};
