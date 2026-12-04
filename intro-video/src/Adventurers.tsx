import {AbsoluteFill, interpolate, useCurrentFrame} from 'remotion';
import {Art} from './Art';
import timing from './timing.json';
export const Adventurers = () => {
  const frame = useCurrentFrame();
  const failure = frame - timing.failureAt;
  const darkness = interpolate(failure, [43, 63, 135], [0, .3, .43], {extrapolateLeft: 'clamp', extrapolateRight: 'clamp'});
  const shake = failure > 46 && failure < 59 ? Math.sin(failure * 2.6) * (59 - failure) * .65 : 0;
  return <AbsoluteFill style={{transform: `translateX(${shake}px) scale(${1 + Math.abs(shake) / 1000})`}}>
    <Art panel="party" progress={frame / timing.party} />
    <AbsoluteFill style={{backgroundColor: '#090606', opacity: darkness}} />
  </AbsoluteFill>;
};
