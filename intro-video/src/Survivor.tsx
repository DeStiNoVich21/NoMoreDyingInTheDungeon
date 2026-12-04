import {AbsoluteFill, interpolate, useCurrentFrame} from 'remotion';
import {Art} from './Art';
import timing from './timing.json';
export const Survivor = () => {
  const frame = useCurrentFrame();
  return <AbsoluteFill>
    <Art panel="wizard" progress={frame / timing.wizard} />
    <AbsoluteFill style={{backgroundColor: '#090909', opacity: interpolate(frame, [timing.wizard - 68, timing.wizard - 10], [0, 1], {extrapolateLeft: 'clamp', extrapolateRight: 'clamp'})}} />
  </AbsoluteFill>;
};
