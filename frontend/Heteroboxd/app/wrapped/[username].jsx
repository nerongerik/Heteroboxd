import { useEffect, useState } from 'react'
import { Image, Platform, ScrollView, StyleSheet, Text, View } from 'react-native'
import Svg, { Circle, Text as SvgText } from 'react-native-svg'
import { useLocalSearchParams } from 'expo-router'
import Head from 'expo-router/head'
import { BaseUrl } from '../../constants/api'
import { Colors } from '../../constants/colors'
import Divider from '../../components/divider'

const strengthColors = [
  Colors.password_meager,
  Colors.password_meh,
  Colors.password_solid,
  Colors.password_acceptable,
  Colors.password_strong,
]

const StatNumber = ({ value }) => (
  <Svg width={112} height={112} style={StyleSheet.absoluteFill}>
    <SvgText x={56} y={56} textAnchor="middle" alignmentBaseline="central"
      fontFamily="Inter_400Regular" fontSize={28} fontWeight="700" fill={Colors.text_title}
      stroke="#000000" strokeWidth={2} paintOrder="stroke">
      {value}
    </SvgText>
  </Svg>
)

const Stat = ({ value, label, color }) => (
  <View style={styles.statColumn}>
    <View style={[styles.statCircle, { backgroundColor: color }]}>
      <StatNumber value={value} />
    </View>
    <Text style={styles.statLabel}>{label}</Text>
  </View>
)

const RatingStat = ({ rating }) => {
  const progress = Math.min(1, Math.max(0, rating / 5))
  const circumference = 2 * Math.PI * 49
  const color = strengthColors[Math.min(4, Math.floor(progress * 5))]
  return (
    <View style={styles.statColumn}>
      <View style={styles.statCircle}>
        <Svg width={112} height={112} style={StyleSheet.absoluteFill}>
          <Circle cx={56} cy={56} r={49} stroke={Colors.card} strokeWidth={8} fill="none" />
          <Circle cx={56} cy={56} r={49} stroke={color} strokeWidth={8} fill="none"
            strokeDasharray={[circumference, circumference]} strokeDashoffset={circumference * (1 - progress)}
            transform="rotate(-90 56 56)" />
        </Svg>
        <StatNumber value={rating.toFixed(2)} />
      </View>
      <Text style={styles.statLabel}>average rating</Text>
    </View>
  )
}

const Portrait = ({ label, name, url, filmsWatched }) => (
  <View style={styles.column}>
    <Text style={styles.label}>{label}</Text>
    {url ? <Image source={{ uri: url }} style={styles.portrait} /> : <View style={styles.portrait} />}
    <Text style={styles.caption}>{name || '—'}</Text>
    <Text style={styles.detail}>{filmsWatched} {filmsWatched === 1 ? 'film' : 'films'} watched</Text>
  </View>
)

const Film = ({ label, title, year, date, url }) => (
  <View style={styles.column}>
    <Text style={styles.label}>{label}</Text>
    {url && url !== 'noposter' ? <Image source={{ uri: url }} style={styles.poster} /> : <View style={styles.poster} />}
    <Text style={styles.caption}>{title ? `${title}${year ? ` (${year})` : ''}` : '—'}</Text>
    <Text style={styles.detail}>{date ? new Intl.DateTimeFormat(undefined, { year: 'numeric', month: 'long', day: 'numeric', timeZone: 'UTC' }).format(new Date(date)) : '—'}</Text>
  </View>
)

export default function Wrapped() {
  const { username } = useLocalSearchParams()
  const [data, setData] = useState(null)
  const [error, setError] = useState(null)

  useEffect(() => {
    if (Platform.OS !== 'web' || typeof username !== 'string') return
    const controller = new AbortController()
    fetch(`${BaseUrl.api}/wrapped/${encodeURIComponent(username)}?year=2026`, { signal: controller.signal })
      .then(response => {
        if (!response.ok) throw new Error(response.status === 404 ? 'This 2026 Wrapped is not available yet.' : 'Could not load this Wrapped.')
        return response.json()
      })
      .then(setData)
      .catch(err => { if (err.name !== 'AbortError') setError(err.message) })
    return () => controller.abort()
  }, [username])

  if (Platform.OS !== 'web') return null

  return (
    <>
      <Head><title>Heteroboxd Wrapped 2026</title></Head>
      <ScrollView style={styles.page} contentContainerStyle={styles.content}>
        <Text style={styles.title}><Text style={styles.orange}>HETEROBOXD</Text> <Text style={styles.blue}>WRAPPED</Text></Text>
        {error ? <Text style={styles.intro}>{error}</Text> : !data ? <Text style={styles.intro}>Loading your Wrapped...</Text> : (
          <>
            <Text style={styles.intro}>Welcome, {data.name}! This is what your 2026 looked like in film:</Text>
            <Divider marginVertical={50} />
            <View style={styles.stats}>
              <Stat value={data.filmsWatched} label="films watched" color={Colors.heteroboxd} />
              <Stat value={data.reviewsRated} label="reviews" color={Colors._heteroboxd} />
              <Stat value={data.hoursWatched} label="hours watched" color={Colors.card} />
              <RatingStat rating={data.avgRating} />
            </View>
            <Divider marginVertical={20} />
            <View style={styles.row}>
              <Portrait label="Favorite Actor" name={data.actorName} url={data.actorHeadshotUrl} filmsWatched={data.favActorFilmsWatched} />
              <Portrait label="Favorite Director" name={data.directorName} url={data.directorHeadshotUrl} filmsWatched={data.favDirectorFilmsWatched} />
            </View>
            <Divider marginVertical={20} />
            <View style={styles.row}>
              <Film label="First film watched this year" title={data.firstFilmTitle} year={data.firstFilmYear} date={data.firstFilmDate} url={data.firstFilmPosterUrl} />
              <Film label="Last film watched this year" title={data.lastFilmTitle} year={data.lastFilmYear} date={data.lastFilmDate} url={data.lastFilmPosterUrl} />
            </View>
            <Text style={styles.closing}>Here's to an even greater 2027! The grace of our Lord Jesus Christ be with you all. Amen.</Text>
          </>
        )}
      </ScrollView>
    </>
  )
}

const styles = StyleSheet.create({
  page: { flex: 1, backgroundColor: Colors.background },
  content: { alignItems: 'center', paddingHorizontal: 20, paddingTop: 24, paddingBottom: 60 },
  title: { fontSize: 30, fontWeight: '700', textAlign: 'center', marginBottom: 36 },
  orange: { color: Colors.heteroboxd },
  blue: { color: Colors._heteroboxd },
  intro: { color: Colors.text_title, fontSize: 18, textAlign: 'center', maxWidth: 700 },
  stats: { flexDirection: 'row', flexWrap: 'wrap', justifyContent: 'center', gap: 24, maxWidth: 800 },
  statColumn: { width: 112, alignItems: 'center', gap: 12 },
  statCircle: { width: 112, height: 112, borderRadius: 56, alignItems: 'center', justifyContent: 'center' },
  statLabel: { color: Colors.text_title, fontSize: 16, textAlign: 'center' },
  row: { flexDirection: 'row', justifyContent: 'center', gap: 20, width: '100%', maxWidth: 680 },
  column: { width: '48%', alignItems: 'center', gap: 12 },
  label: { color: Colors.text_title, fontSize: 17, textAlign: 'center' },
  portrait: { width: 150, height: 180, backgroundColor: Colors.card, borderRadius: 8 },
  poster: { width: 150, height: 225, backgroundColor: Colors.card, borderRadius: 8 },
  caption: { color: Colors.text_title, fontSize: 16, textAlign: 'center' },
  detail: { color: Colors.text_placeholder, fontSize: 14, textAlign: 'center' },
  closing: { color: Colors.text_title, fontSize: 17, textAlign: 'center', maxWidth: 700, marginTop: 50 },
})
