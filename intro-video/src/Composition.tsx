import {Audio} from '@remotion/media';
import {AbsoluteFill, Composition, Folder, Sequence, staticFile, useVideoConfig} from 'remotion';
import {Kingdom} from './Kingdom';
import {EvilGod} from './EvilGod';
import {Adventurers} from './Adventurers';
import {Survivor} from './Survivor';
import {FilmFinish} from './Art';
import {Rupture, PageTurn, BurnPage} from './PageTransitions';

export const Intro = () => {
  const {fps} = useVideoConfig();
  return <AbsoluteFill style={{backgroundColor: '#090909'}}>
    <Sequence name="01 · The forgotten kingdom" from={0} durationInFrames={349} premountFor={fps}><Kingdom /></Sequence>
    <Sequence name="02 · The forbidden god" from={349} durationInFrames={298} premountFor={fps}><EvilGod /></Sequence>
    <Sequence name="03 · The legendary party" from={647} durationInFrames={495} premountFor={fps}><Adventurers /></Sequence>
    <Sequence name="04 · The surviving wizard" from={1142} durationInFrames={646} premountFor={fps}><Survivor /></Sequence>
    <Sequence name="Wormhole · torn paper" from={337} durationInFrames={18} premountFor={fps}><Rupture /></Sequence>
    <Sequence name="Turning the page" from={620} durationInFrames={36} premountFor={fps}><PageTurn /></Sequence>
    <Sequence name="Burning the page" from={1094} durationInFrames={66} premountFor={fps}><BurnPage /></Sequence>
    <Audio name="Narrator · kingdom" src={staticFile('narration-1.wav')} from={42} premountFor={fps} />
    <Audio name="Narrator · forbidden god" src={staticFile('narration-2.wav')} from={373} premountFor={fps} />
    <Audio name="Narrator · legendary party" src={staticFile('narration-3.wav')} from={674} premountFor={fps} />
    <Audio name="Narrator · they failed" src={staticFile('narration-4.wav')} from={925} premountFor={fps} />
    <Audio name="Narrator · the wizard" src={staticFile('narration-5.wav')} from={1172} premountFor={fps} />
    <Audio name="Narrator · one last chance" src={staticFile('narration-6.wav')} from={1445} premountFor={fps} />
    <Audio name="Original fantasy score · The Last Witness" src={staticFile('fantasy-score.wav')} volume={0.85} premountFor={fps} />
    <Audio name="Atmosphere · suspended fifths" src={staticFile('ambience.wav')} volume={0.18} premountFor={fps} />
    <Audio name="Paper rupture" src={staticFile('rupture.wav')} from={337} volume={0.65} premountFor={fps} />
    <Audio name="Page turn" src={staticFile('page-turn.wav')} from={620} volume={0.9} premountFor={fps} />
    <Audio name="Failure impact" src={staticFile('failure.wav')} from={972} volume={0.8} premountFor={fps} />
    <Audio name="Burning paper" src={staticFile('burn.wav')} from={1094} volume={0.65} premountFor={fps} />
    <FilmFinish />
  </AbsoluteFill>;
};

export const MyComposition = () => <>
  <Composition id="FantasyIntro" component={Intro} durationInFrames={1788} fps={30} width={1920} height={1080} />
  <Folder name="Scenes">
    <Composition id="Kingdom" component={Kingdom} durationInFrames={349} fps={30} width={1920} height={1080} />
    <Composition id="EvilGod" component={EvilGod} durationInFrames={298} fps={30} width={1920} height={1080} />
    <Composition id="LegendaryParty" component={Adventurers} durationInFrames={495} fps={30} width={1920} height={1080} />
    <Composition id="Survivor" component={Survivor} durationInFrames={646} fps={30} width={1920} height={1080} />
  </Folder>
</>;
