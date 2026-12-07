import { useCallback, useEffect, useMemo, useState } from 'react'
import { ActivityIndicator, Animated, FlatList, Image, Linking, Modal, PanResponder, Platform, Pressable, RefreshControl, ScrollView, StyleSheet, Text, useWindowDimensions, Vibration, View } from 'react-native'
import AsyncStorage from '@react-native-async-storage/async-storage'
import Explore from '../assets/icons/explore.svg'
import Search from '../assets/icons/search.svg'
import Ranking from '../assets/icons/ranking.svg'
import Review from '../assets/icons/review.svg'
import Watchlist from '../assets/icons/bookmark.svg'
import Heart from '../assets/icons/heart.svg'
import About from '../assets/icons/about.svg'
import Android from '../assets/icons/android.svg'
import Import from '../assets/icons/import.svg'
import Contact from '../assets/icons/contact.svg'
import Notif from '../assets/icons/notifications.svg'
import X from '../assets/icons/x.svg'
import Profile from '../assets/icons/profile.svg'
import Slide from '../assets/icons/slide.svg'
import List from '../assets/icons/list.svg'
import Comments from '../assets/icons/comments.svg'
import { Link, useFocusEffect, useNavigation, useRouter } from 'expo-router'
import Head from 'expo-router/head'
import * as auth from '../helpers/auth'
import * as format from '../helpers/format'
import { useAuth } from '../hooks/useAuth'
import { useTrending } from '../hooks/useTrending'
import { usePopular } from '../hooks/usePopular'
import { BaseUrl } from '../constants/api'
import { Colors } from '../constants/colors'
import Author from '../components/author'
import HText from '../components/htext'
import { Poster } from '../components/poster'
import SideNav from '../components/sideNav'
import Stars from '../components/stars'
import { UserAvatar } from '../components/userAvatar'
import Interact from '../components/interact'
import SlidingMenu from '../components/slidingMenu'
import { useSafeAreaInsets } from 'react-native-safe-area-context'
import ReviewText from '../components/reviewText'

const PAGE_SIZE = 10
const SHOW_WRAPPED_PROMPT = new Date().getFullYear() === 2026 && new Date().getMonth() === 11

const Home = () => {
  const { user, isValidSession } = useAuth()
  const { trending } = useTrending()
  const { popular } = usePopular()
  const [ reviews, setReviews ] = useState(null)
  const [ lists, setLists ] = useState(null)
  const [ notifs, setNotifs ] = useState(false)
  const { width, height } = useWindowDimensions()
  const router = useRouter()
  const navigation = useNavigation()
  const [ menuShown, setMenuShown ] = useState(false)
  const slideAnim = useState(new Animated.Value(0))[0]
  const [ menuShown2, setMenuShown2 ] = useState(false)
  const slideAnim2 = useState(new Animated.Value(0))[0]
  const [ refreshing, setRefreshing ] = useState(false)
  const [ refreshKey, setRefreshKey ] = useState(0)
  const [ selected, setSelected ] = useState(null)
  const [ showLb, setShowLb ] = useState(false)
  const [ showWrapped, setShowWrapped ] = useState(false)
  const insets = useSafeAreaInsets()
  const [ revealedSpoilers, setRevealedSpoilers ] = useState(() => new Set())

  useEffect(() => {
    if (!SHOW_WRAPPED_PROMPT || !user?.username) return
    let active = true
    AsyncStorage.getItem('wrapped_2026').then(async value => {
      if (value === 'true' || !active) return
      await AsyncStorage.setItem('wrapped_2026', 'false')
      if (active) setShowWrapped(true)
    }).catch(() => {})
    return () => { active = false }
  }, [user?.username])

  const openWrapped = async () => {
    await AsyncStorage.setItem('wrapped_2026', 'true')
    setShowWrapped(false)
    await Linking.openURL(`https://www.heteroboxd.com/wrapped/${encodeURIComponent(user.username)}`)
  }

  const dismissWrapped = async () => {
    await AsyncStorage.setItem('wrapped_2026', 'false')
    setShowWrapped(false)
  }

  const translateX = slideAnim.interpolate({inputRange: [0, 1], outputRange: [-300, 0]})
  const openMenu = useCallback(() => {
    setMenuShown(true)
    Animated.timing(slideAnim, {
      toValue: 1,
      duration: 150,
      useNativeDriver: true
    }).start()
  }, [slideAnim])
  const closeMenu = useCallback(() => {
    Animated.timing(slideAnim, {
      toValue: 0,
      duration: 150,
      useNativeDriver: true
    }).start(() => setMenuShown(false))
  }, [slideAnim])

  const translateY2 = slideAnim2.interpolate({inputRange: [0, 1], outputRange: [300, 0]})
  const openMenu2 = useCallback((id) => {
    if (!user) return
    if (Platform.OS === 'android') Vibration.vibrate(30)
    setSelected(id)
    setMenuShown2(true)
    Animated.timing(slideAnim2, {
      toValue: 1,
      duration: 150,
      useNativeDriver: true,
    }).start()
  }, [user, slideAnim2])
  const closeMenu2 = useCallback(() => {
    setSelected(null)
    Animated.timing(slideAnim2, {
      toValue: 0,
      duration: 150,
      useNativeDriver: true,
    }).start(() => setMenuShown2(false))
  }, [slideAnim2])
  
  const navPress = (path) => {
    setMenuShown(false)
    if (path === 'lb') Linking.openURL('https://www.heteroboxd.com/import/data')
    else router.push(path)
  }

  const getFriendsActivity = useCallback(async () => {
    if (!user || !(await isValidSession())) {
      return
    }
    try {
      const jwt = await auth.getJwt()
      const res = await fetch(`${BaseUrl.api}/users/friends?Page=1&PageSize=${PAGE_SIZE/2.5}&Sort=${'DATE CREATED'}&Desc=${true}`, {
        headers: { 'Authorization': `Bearer ${jwt}` }
      })
      if (res.ok) {
        const json = await res.json()
        setReviews(json.reviews.items)
        setLists(json.lists.items)
      } else {
        setReviews([])
        setLists([])
        console.log('failed to fetch friends; internal server error.')
      }
    } catch {
      setReviews([])
      setLists([])
      console.log('failed to fetch friends; network error.')
    }
  }, [user, refreshKey])

  const onRefresh = useCallback(() => {
    setRefreshing(true)
    setRefreshKey(prev => prev + 1)
    setTimeout(() => setRefreshing(false), 600)
  }, [])

  useFocusEffect(
    useCallback(() => {
      (async () => {
        if (!user || !(await isValidSession())) {
          return
        }
        try {
          const jwt = await auth.getJwt()
          const res = await fetch(`${BaseUrl.api}/notifications/count`, {
            headers: { 'Authorization': `Bearer ${jwt}` }
          })
          if (res.ok) {
            const json = await res.json()
            setNotifs(json > 0)
            if (json > 0 && Platform.OS === 'android') Vibration.vibrate(30)
          } else {
            console.log('failed to count notifs; internal server error.')
          }
        } catch {
          console.log('failed to count notifs; network error.')
        }
      })()
    }, [user, refreshKey])
  )

  useFocusEffect(
    useCallback(() => {
      (async () => {
        if (!user?.lb) {
          await new Promise(s => setTimeout(s, 1500))
          setShowLb(true)
          await new Promise(s => setTimeout(s, 300000))
          setShowLb(false)
        }
      })()
    }, [user])
  )

  const revealSpoiler = useCallback((reviewId) => {
    setRevealedSpoilers(prev => {
      const next = new Set(prev)
      next.add(reviewId)
      return next
    })
  }, [])
  
  const isRevealed = useCallback((reviewId) => revealedSpoilers.has(reviewId), [revealedSpoilers])

  const widescreen = useMemo(() => width > 1000, [width])
  const shortscreen = useMemo(() => height < 700, [height])

  useEffect(() => {
    navigation.setOptions({
      headerStyle: {height: widescreen ? 125 : 75, backgroundColor: Colors.background},
      headerTitle: () => (
          <Image
            source={require('../assets/hboxd.png')}
            style={{width: widescreen ? 250 : 150, height: widescreen ? 125 : 75, resizeMode: 'contain'}}
          />
        ),
      headerTitleAlign: 'center',
      headerRight: () => {
        if (widescreen) return null
        return (
          <Pressable onPress={() => router.push('/search')} style={{marginRight: Platform.OS === 'web' ? 15 : null}}>
            <Search width={24} height={24} fill={Colors.text} />
          </Pressable>
        )
      },
      headerLeft: () => {
        if (widescreen) return null
        return (
          <View style={{width: 28, height: 28, marginLeft: Platform.OS === 'web' ? 15 : null}}>
            <Pressable onPress={openMenu}>
              <Slide width={28} height={28} fill={Colors.text} />
            </Pressable>
            {notifs && <View style={[styles.badge, {top: 1, right: 0}]} />}
          </View>
        )
      }
    })
  }, [navigation, user, notifs, widescreen, router, openMenu, refreshKey])

  useEffect(() => {
    getFriendsActivity()
  }, [getFriendsActivity])

  const spacing = useMemo(() => widescreen ? 50 : 5, [widescreen])
  const maxRowWidth = useMemo(() => widescreen ? 1000 : width * 0.95, [widescreen, width])
  const colPosterWidth = useMemo(() => (maxRowWidth - spacing * 4) / 4.1, [maxRowWidth, spacing])
  const colPosterHeight = useMemo(() => colPosterWidth * (3 / 2), [colPosterWidth])
  const listSpacing = useMemo(() => (widescreen ? 30 : 5), [widescreen])
  const listMaxRowWidth = useMemo(() => (widescreen ? 900 : width * 0.95), [widescreen, width])
  const posterWidth = useMemo(() => (listMaxRowWidth - listSpacing * 4) / 4, [listMaxRowWidth, listSpacing])
  const posterHeight = useMemo(() => posterWidth * (3 / 2), [posterWidth])
  const panResponder = useMemo(() => Platform.OS !== 'web' ? PanResponder.create({
    onMoveShouldSetPanResponder: (evt, gestureState) => {
      const { dx, dy } = gestureState
      return Math.abs(dx) > Math.abs(dy) && Math.abs(dx) > 10
    },
    onPanResponderRelease: (evt, gestureState) => {
      if (gestureState.dx > 0) {
        openMenu()
      } else if (gestureState.dx < 0) {
        if (menuShown) closeMenu()
        else router.push('/search')
      }
    },
  }) : null, [openMenu, closeMenu, router, menuShown])

  return (
    <>
    <Modal visible={showWrapped && !!user} transparent animationType="fade" onRequestClose={dismissWrapped}>
      <View style={wrappedStyles.overlay}>
        <View style={wrappedStyles.card}>
          <Text style={wrappedStyles.title}>Heteroboxd Wrapped is Here!</Text>
          <Text style={wrappedStyles.body}>Check out what your 2026 looks like in film.</Text>
          <Pressable style={wrappedStyles.button} onPress={openWrapped}>
            <Text style={wrappedStyles.buttonText}>Sure!</Text>
          </Pressable>
          <Pressable style={wrappedStyles.dismiss} onPress={dismissWrapped}>
            <Text style={wrappedStyles.dismissText}>Later.</Text>
          </Pressable>
        </View>
      </View>
    </Modal>
    <Head>
      <title>Heteroboxd</title>
      <meta name="description" content="Heteroboxd is an open-source, free-speech, social film discovery platform. Track, rate, and review the films you've seen, or add new ones to your watchlist; share your criticism, interact with other users, create your own custom lists, and much more!" />
      <meta property="og:title" content="Heteroboxd" />
      <meta property="og:description" content="Heteroboxd is an open-source, free-speech, social film discovery platform. Track, rate, and review the films you've seen, or add new ones to your watchlist; share your criticism, interact with other users, create your own custom lists, and much more!" />
      <link rel="icon" type="image/x-icon" href="https://www.heteroboxd.com/favicon.ico" />
      <link rel="icon" type="image/png" href="https://www.heteroboxd.com/favicon.png" sizes="48x48" />
    </Head>
    <View {...(panResponder?.panHandlers ?? {})} style={{flex: 1, alignItems: 'center', justifyContent: 'center', paddingBottom: 50, backgroundColor: Colors.background}}>
      {
        !widescreen ? (
          <SideNav
            menuShown={menuShown} 
            closeMenu={closeMenu} 
            translateX={translateX} 
            width={width} 
            height={height}
            footerImage={require('../assets/footer.png')}
          >
            <View style={{flex: 1, justifyContent: 'flex-start', paddingLeft: 5}}>
              <Pressable onPress={() => navPress(`/films/explore`)} style={{marginBottom: shortscreen ? 10 : 20, flexDirection: 'row', alignItems: 'center', justifyContent: 'flex-start'}}>
                <View style={{width: 40, alignItems: 'center'}}>
                <Explore width={24} height={24} fill={Colors.text} />
                </View>
                <HText style={{fontSize: shortscreen ? 18 : 20, fontWeight: '500', color: Colors.text}}>Explore Films</HText>
              </Pressable>
              <Pressable onPress={() => navPress(`/lists/explore?filter=${'ALL'}&value=${'POPULARITY'}`)} style={{marginBottom: user?.userId ? shortscreen ? 10 : 20 : null, flexDirection: 'row', alignItems: 'center', justifyContent: 'flex-start'}}>
                <View style={{width: 40, alignItems: 'center'}}>
                <Ranking width={24} height={24} fill={Colors.text} />
                </View>
                <HText style={{fontSize: shortscreen ? 18 : 20, fontWeight: '500', color: Colors.text}}>Popular Lists</HText>
              </Pressable>
              {
                user?.userId && (
                  <>
                    <Pressable onPress={() => navPress(`/reviews/user/${user.userId}`)} style={{marginBottom: shortscreen ? 10 : 20, flexDirection: 'row', alignItems: 'center', justifyContent: 'flex-start'}}>
                      <View style={{width: 40, alignItems: 'center'}}>
                      <Review height={26} width={26} fill={Colors.text} />
                      </View>
                      <HText style={{fontSize: shortscreen ? 18 : 20, fontWeight: '500', color: Colors.text}}>Your Reviews</HText>
                    </Pressable>
                    <Pressable onPress={() => navPress(`/films/watchlist/${user.userId}`)} style={{marginBottom: shortscreen ? 10 : 20, flexDirection: 'row', alignItems: 'center', justifyContent: 'flex-start'}}>
                      <View style={{width: 40, alignItems: 'center'}}>
                      <Watchlist height={28} width={28} fill={Colors.text} />
                      </View>
                      <HText style={{fontSize: shortscreen ? 18 : 20, fontWeight: '500', color: Colors.text}}>Watchlist</HText>
                    </Pressable>
                    <Pressable onPress={() => navPress(`/likes/${user.userId}`)} style={{flexDirection: 'row', alignItems: 'center', justifyContent: 'flex-start'}}>
                      <View style={{width: 40, alignItems: 'center'}}>
                      <Heart height={22} width={22} fill={Colors.text} />
                      </View>
                      <HText style={{fontSize: shortscreen ? 18 : 20, fontWeight: '500', color: Colors.text}}>Recently Liked</HText>
                    </Pressable>
                  </>
                )
              }

              <View style={{height: 1, width: '90%', alignSelf: 'center', marginVertical: shortscreen ? 10 : 20, backgroundColor: Colors.text}} />

              <Pressable onPress={() => navPress(`lb`)} style={{flexDirection: 'row', alignItems: 'center', justifyContent: 'flex-start'}}>
                <View style={{width: 40, alignItems: 'center'}}>
                <Import height={20} width={20} />
                </View>
                <HText style={{fontSize: shortscreen ? 18 : 20, fontWeight: '500'}}>
                  <HText style={{color: '#656f76'}}>Import from </HText><HText style={{color: '#ff8000'}}>Let</HText><HText style={{color: '#00e054'}}>ter</HText><HText style={{color: '#40bcf4'}}>boxd</HText>
                </HText>
              </Pressable>

              <View style={{height: 1, width: '90%', alignSelf: 'center', marginVertical: shortscreen ? 10 : 20, backgroundColor: Colors.text}} />

              <Pressable onPress={() => navPress(`/about`)} style={{marginBottom: shortscreen ? 10 : 20, flexDirection: 'row', alignItems: 'center', justifyContent: 'flex-start'}}>
                <View style={{width: 40, alignItems: 'center'}}>
                <About height={24} width={24} fill={Colors.text} />
                </View>
                <HText style={{fontSize: shortscreen ? 18 : 20, fontWeight: '500', color: Colors.text}}>About</HText>
              </Pressable>
              <Pressable onPress={() => navPress(`/contact`)} style={{marginBottom: shortscreen ? 10 : 20, flexDirection: 'row', alignItems: 'center', justifyContent: 'flex-start'}}>
                <View style={{width: 40, alignItems: 'center'}}>
                <Contact height={22} width={22} fill={Colors.text} />
                </View>
                <HText style={{fontSize: shortscreen ? 18 : 20, fontWeight: '500', color: Colors.text}}>Contact</HText>
              </Pressable>
              {
                user?.userId ? (
                  <>
                    <Pressable onPress={() => navPress(`/notifications`)} style={{marginBottom: shortscreen ? 10 : 20, flexDirection: 'row', alignItems: 'center', justifyContent: 'flex-start'}}>
                      <View style={{width: 40, alignItems: 'center'}}>
                      <View style={{width: 24, height: 24}}>
                        <Notif height={24} width={24} fill={notifs ? Colors.text_title : Colors.text} />
                        {notifs && <View style={[styles.badge, {top: 2, right: 2}]} />}
                      </View>
                      </View>
                      <HText style={{fontSize: shortscreen ? 18 : 20, fontWeight: notifs ? '700' : '500', color: notifs ? Colors.text_title : Colors.text}}>Notifications</HText>
                    </Pressable>
                    <Pressable onPress={() => navPress(`/profile/${user.userId}`)} style={{flexDirection: 'row', alignItems: 'center', justifyContent: 'flex-start'}}>
                      <View style={{width: 40, alignItems: 'center'}}>
                      <UserAvatar pictureUrl={user.pictureUrl || null} style={{width: 32, height: 32, borderRadius: 16}} />
                      </View>
                      <HText style={{fontSize: shortscreen ? 18 : 20, fontWeight: '500', color: Colors.text}}>Profile</HText>
                    </Pressable>
                  </>
                ) : (
                  <Pressable onPress={() => navPress(`/login`)} style={{flexDirection: 'row', alignItems: 'center', justifyContent: 'flex-start'}}>
                    <View style={{width: 40, alignItems: 'center'}}>
                    <Profile width={26} height={26} />
                    </View>
                    <HText style={{fontSize: shortscreen ? 18 : 20, fontWeight: '500', color: Colors.text}}>Login</HText>
                  </Pressable>
                )
              }
            </View>
          </SideNav>
        ) : (
          <View style={{width: width - 50, alignSelf: 'center', flexDirection: 'row', alignItems: 'center', gap: 15, justifyContent: 'center', marginBottom: 15}}>
            <Pressable onPress={() => navPress('search')} style={{flexDirection: 'row', alignItems: 'center', justifyContent: 'flex-start'}}>
              <View style={{width: 30, alignItems: 'center'}}>
              <Search width={24} height={24} fill={Colors.text} />
              </View>
              <HText style={{fontSize: 16, fontWeight: '500', color: Colors.text}}>Search</HText>
            </Pressable>
            <Pressable onPress={() => navPress(`/films/explore`)} style={{flexDirection: 'row', alignItems: 'center', justifyContent: 'flex-start'}}>
              <View style={{width: 30, alignItems: 'center'}}>
              <Explore width={24} height={24} fill={Colors.text} />
              </View>
              <HText style={{fontSize: 16, fontWeight: '500', color: Colors.text}}>Explore Films</HText>
            </Pressable>
            <Pressable onPress={() => navPress(`/lists/explore?filter=${'ALL'}&value=${'POPULARITY'}`)} style={{flexDirection: 'row', alignItems: 'center', justifyContent: 'flex-start'}}>
              <View style={{width: 30, alignItems: 'center'}}>
              <Ranking width={26} height={26} fill={Colors.text} />
              </View>
              <HText style={{fontSize: 16, fontWeight: '500', color: Colors.text}}>Popular Lists</HText>
            </Pressable>
            {
              user?.userId && (
                <>
                  <Pressable onPress={() => navPress(`/reviews/user/${user.userId}`)} style={{flexDirection: 'row', alignItems: 'center', justifyContent: 'flex-start'}}>
                    <View style={{width: 30, alignItems: 'center'}}>
                    <Review height={26} width={26} fill={Colors.text} />
                    </View>
                    <HText style={{fontSize: 16, fontWeight: '500', color: Colors.text}}>Your Reviews</HText>
                  </Pressable>
                  <Pressable onPress={() => navPress(`/films/watchlist/${user.userId}`)} style={{flexDirection: 'row', alignItems: 'center', justifyContent: 'flex-start'}}>
                    <View style={{width: 30, alignItems: 'center'}}>
                    <Watchlist height={28} width={28} fill={Colors.text} />
                    </View>
                    <HText style={{fontSize: 16, fontWeight: '500', color: Colors.text}}>Watchlist</HText>
                  </Pressable>
                  <Pressable onPress={() => navPress(`/likes/${user.userId}`)} style={{flexDirection: 'row', alignItems: 'center', justifyContent: 'flex-start'}}>
                    <View style={{width: 30, alignItems: 'center'}}>
                    <Heart height={22} width={22} fill={Colors.text} />
                    </View>
                    <HText style={{fontSize: 16, fontWeight: '500', color: Colors.text}}>Recently Liked</HText>
                  </Pressable>
                </>
              )
            }
            <Pressable onPress={() => navPress(`/about`)} style={{flexDirection: 'row', alignItems: 'center', justifyContent: 'flex-start'}}>
              <View style={{width: 30, alignItems: 'center'}}>
              <About height={24} width={24} fill={Colors.text} />
              </View>
              <HText style={{fontSize: 16, fontWeight: '500', color: Colors.text}}>About</HText>
            </Pressable>
            <Pressable onPress={() => navPress(`/contact`)} style={{flexDirection: 'row', alignItems: 'center', justifyContent: 'flex-start'}}>
              <View style={{width: 30, alignItems: 'center'}}>
              <Contact height={22} width={22} fill={Colors.text} />
              </View>
              <HText style={{fontSize: 16, fontWeight: '500', color: Colors.text}}>Contact</HText>
            </Pressable>
            {
              user?.userId ? (
                <>
                  <Pressable onPress={() => navPress(`/notifications`)} style={{flexDirection: 'row', alignItems: 'center', justifyContent: 'flex-start'}}>
                    <View style={{width: 30, alignItems: 'center'}}>
                    <View style={{width: 24, height: 24}}>
                      <Notif height={24} width={24} fill={notifs ? Colors.text_title : Colors.text} />
                      {notifs && <View style={[styles.badge, {top: 1, right: 1}]} />}
                    </View>
                    </View>
                    <HText style={{fontSize: 16, fontWeight: notifs ? '700' : '500', color: notifs ? Colors.text_title : Colors.text}}>Notifications</HText>
                  </Pressable>
                  <Pressable onPress={() => navPress(`/profile/${user.userId}`)} style={{flexDirection: 'row', alignItems: 'center', justifyContent: 'flex-start'}}>
                    <View style={{width: 30, alignItems: 'center'}}>
                    <UserAvatar pictureUrl={user.pictureUrl || null} style={{width: 28, height: 28, borderRadius: 14}} />
                    </View>
                    <HText style={{fontSize: 16, fontWeight: '500', color: Colors.text}}>Profile</HText>
                  </Pressable>
                </>
              ) : (
                <Pressable onPress={() => navPress(`/login`)} style={{flexDirection: 'row', alignItems: 'center', justifyContent: 'flex-start'}}>
                  <View style={{width: 30, alignItems: 'center'}}>
                  <Profile width={26} height={26} />
                  </View>
                  <HText style={{fontSize: 16, fontWeight: '500', color: Colors.text}}>Login</HText>
                </Pressable>
              )
            }
          </View>
        )
      }

      <ScrollView
        contentContainerStyle={{width: widescreen ? 1000 : width*0.95, alignSelf: 'center', marginTop: widescreen ? 35 : null}}
        showsVerticalScrollIndicator={false}
        refreshControl={<RefreshControl refreshing={refreshing} onRefresh={onRefresh} />}
      >
        { (Platform.OS === 'web' && /android/i.test(navigator.userAgent)) &&
          <View style={{backgroundColor: Colors.card, borderWidth: 1, borderColor: Colors.text_title, alignSelf: 'flex-end', marginTop: 5, borderRadius: 5, marginBottom: 10 }}>
            <Pressable style={{padding: 5, justifyContent: 'center', alignItems: 'center', flexDirection: 'row'}} onPress={() => Linking.openURL('https://play.google.com/store/apps/details?id=com.nerongerik.heteroboxd')}>
              <Android width={20} height={20} />
              <HText style={{color: Colors.text, fontWeight: '600'}}> Get the App</HText>
            </Pressable>
          </View>
        }

        <HText style={{color: Colors.text_title, fontSize: widescreen ? 32 : 24, fontWeight: 'bold', textAlign: 'center'}}>What are we watching today, {user?.name || 'stranger'}?</HText>

        <HText style={[styles.regionalTitle, {marginBottom: 10, marginTop: widescreen ? 50 : 30}]}>Trending Globally</HText>
        <View 
          style={{width: colPosterWidth * 4.1 + spacing * 4, maxWidth: '100%', alignSelf: 'center'}}>
          {!trending ? (
            <View style={{width: '100%', alignItems: 'center', paddingVertical: 30}}>
              <ActivityIndicator size='large' color={Colors.text_link} />
            </View>
          ) : (
            <FlatList
              horizontal
              showsHorizontalScrollIndicator={widescreen}
              style={{maxWidth: Math.min(width * 0.95, 1000), paddingBottom: 10}}
              contentContainerStyle={{alignItems: 'center'}}
              data={trending}
              keyExtractor={(item) => item.filmId.toString()}
              ListEmptyComponent={<View style={{width: maxRowWidth, alignSelf: 'center', alignItems: 'center', paddingVertical: 30}}><HText style={styles.text}>Nothing to see here.</HText></View>}
              renderItem={({ item }) => {
                return (
                  <Pressable
                    onPress={() => router.push(`/film/${item.filmId}`)}
                    onLongPress={() => openMenu2(item.filmId)}
                    style={{marginRight: spacing}}
                  >
                    <Poster
                      posterUrl={item.filmPosterUrl || 'noposter'}
                      style={{
                        width: colPosterWidth,
                        height: colPosterHeight,
                        borderRadius: 6,
                        borderWidth: 2,
                        borderColor: Colors.border_color,
                      }}
                    />
                  </Pressable>
                )
              }}
            />
          )}
        </View>
        
        <Pressable onPress={() => router.push(`/films/explore?filter=${'ALL'}&value=${'POPULARITY'}`)}>
          <HText style={[styles.regionalTitle, {marginBottom: 10, marginTop: widescreen ? 50 : 30}]}>Popular on Heteroboxd</HText>
        </Pressable>
        <View style={{width: colPosterWidth * 4.1 + spacing * 4, maxWidth: '100%', alignSelf: 'center'}}>
          {!popular ? (
            <View style={{width: '100%', alignItems: 'center', paddingVertical: 30}}>
              <ActivityIndicator size='large' color={Colors.text_link} />
            </View>
          ) : (
            <FlatList
              horizontal
              showsHorizontalScrollIndicator={widescreen}
              style={{maxWidth: Math.min(width * 0.95, 1000), paddingBottom: 10}}
              contentContainerStyle={{alignItems: 'center'}}
              data={popular}
              keyExtractor={(item) => item.id.toString()}
              ListEmptyComponent={<View style={{width: maxRowWidth, alignSelf: 'center', alignItems: 'center', paddingVertical: 30}}><HText style={styles.text}>Nothing to see here.</HText></View>}
              renderItem={({ item }) => {
                return (
                  <Pressable
                    onPress={() => router.push(`/film/${item.id}`)}
                    onLongPress={() => openMenu2(item.id)}
                    style={{marginRight: spacing}}
                  >
                    <Poster
                      posterUrl={item.posterUrl || 'noposter'}
                      style={{
                        width: colPosterWidth,
                        height: colPosterHeight,
                        borderRadius: 6,
                        borderWidth: 2,
                        borderColor: Colors.border_color,
                      }}
                    />
                  </Pressable>
                )
              }}
            />
          )}
        </View>

        {
          user ? (
            <>
              {(!reviews || !lists) && (
                <>
                  <HText style={[styles.regionalTitle, {marginBottom: 10, marginTop: widescreen ? 50 : 30}]}>New from Friends</HText>
                  <View style={{width: widescreen ? 1000 : width*0.95, alignSelf: 'center'}}>
                    <View style={{width: '100%', alignItems: 'center', paddingVertical: 30}}>
                      <ActivityIndicator size='large' color={Colors.text_link} />
                    </View>
                  </View>
                </>
              )}
              {reviews && lists && (
                <>
                  {reviews.length === 0 && lists.length === 0 ? (
                    <>
                      <HText style={[styles.regionalTitle, {marginBottom: 10, marginTop: widescreen ? 50 : 30}]}>New from Friends</HText>
                      <View style={{width: widescreen ? 1000 : width*0.95, alignSelf: 'center'}}>
                        <View style={{ width: '90%', paddingVertical: 30, alignSelf: 'center' }}>
                          <HText style={{textAlign: 'center', fontSize: widescreen ? 20 : 16, color: Colors.text}}>Nothing to see here! Might be time to find some new friends...</HText>
                        </View>
                      </View>
                    </>
                  ) : (
                    <>
                      {reviews.length > 0 && (
                        <>
                          <HText style={[styles.regionalTitle, {marginBottom: 10, marginTop: widescreen ? 50 : 30}]}>Your Friends Watched</HText>
                          <View style={{width: widescreen ? 1000 : width*0.95, alignSelf: 'center'}}>
                            <View style={{ width: Math.min(width * 0.95, 1000), paddingBottom: 10, alignItems: 'center' }}>
                              {reviews.map((item) => (
                                <View key={item.id.toString()} style={[styles.card, { marginBottom: 10 }]}>
                                  <View style={{marginLeft: 5, flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center'}}>
                                    <Author
                                      userId={item.authorId}
                                      url={item.authorPictureUrl || null}
                                      name={format.sliceText(item.authorName || 'Anonymous', widescreen ? 50 : 25)}
                                      username={item.authorUserName ? format.sliceText(item.authorUserName, widescreen ? 50 : 25) : null}
                                      admin={item.admin}
                                      router={router}
                                      widescreen={widescreen}
                                      dim={widescreen ? 40 : 30}
                                    />
                                    <Stars size={widescreen ? 30 : 20} rating={item.rating} readonly={true} padding={false} align={'flex-end'} />
                                  </View>
                                  <Pressable onPress={() => router.push(`/review/${item.id}`)}>
                                    <HText style={{ padding: 5, fontWeight: '600', textAlign: 'left', fontSize: widescreen ? 20 : 16, color: Colors.text_title }}>{format.sliceText(item.filmTitle || '', widescreen ? 100 : 50)}</HText>
                                    <View style={{ flexDirection: 'row', alignItems: 'center', justifyContent: 'flex-start' }}>
                                      <View style={{ width: colPosterWidth, height: colPosterHeight, marginRight: 5 }}>
                                        <Poster
                                          posterUrl={item.filmPosterUrl || 'noposter'}
                                          style={{
                                            width: colPosterWidth,
                                            height: colPosterHeight,
                                            borderWidth: 2,
                                            borderRadius: 6,
                                            borderColor: Colors.border_color
                                          }}
                                        />
                                      </View>
                                      <ReviewText
                                        text={item.text}
                                        width={maxRowWidth - posterWidth - 10}
                                        maxHeight={posterHeight}
                                        spoiler={(!item.spoiler || isRevealed(item.id))}
                                        revealSpoiler={() => revealSpoiler(item.id)}
                                        widescreen={widescreen}
                                      />
                                    </View>
                                    <View style={styles.statsRow}>
                                      <Heart height={widescreen ? 16 : 12} width={widescreen ? 16 : 12} fill={Colors.heteroboxd} />
                                      <HText style={[styles.statText, {fontSize: widescreen ? 16 : 12}]}>{format.formatCount(item.likeCount)}</HText>
                                      <Comments height={widescreen ? 18 : 14} width={widescreen ? 18 : 14} />
                                      <HText style={[styles.statText, {color: Colors.text, fontSize: widescreen ? 16 : 12}]}>{format.formatCount(item.commentCount)}</HText>
                                    </View>
                                  </Pressable>
                                </View>
                              ))}
                            </View>
                          </View>
                        </>
                      )}
                      {lists.length > 0 && (
                        <>
                          <HText style={[styles.regionalTitle, {marginBottom: 10, marginTop: widescreen ? 50 : 30}]}>New from Friends</HText>
                          <View style={{width: widescreen ? 1000 : width*0.95, alignSelf: 'center'}}>
                            <View style={{width: Math.min(width * 0.95, 1000), paddingBottom: 10, alignItems: 'center'}}>
                              {lists.map((item) => (
                                <View key={item.id.toString()} style={[styles.card, {marginBottom: 10}]}>
                                  <View style={{marginLeft: 5, marginBottom: -5}}>
                                    <Author
                                      userId={item.authorId}
                                      url={item.authorPictureUrl || null}
                                      name={format.sliceText(item.authorName || 'Anonymous', widescreen ? 50 : 25)}
                                      username={item.authorUserName ? format.sliceText(item.authorUserName, widescreen ? 50 : 25) : null}
                                      admin={item.admin}
                                      router={router}
                                      widescreen={widescreen}
                                      dim={widescreen ? 40 : 30}
                                    />
                                  </View>
                                  <Pressable onPress={() => router.push(`/list/${item.id}`)}>
                                    <HText style={[styles.listTitle, {fontSize: widescreen ? 20 : 16}]}>{format.sliceText(item.name || '', widescreen ? 80 : 40)}</HText>
                                    <View style={{flexDirection: 'row', justifyContent: 'center'}}>
                                      {
                                        item.films.map((film, i) => (
                                          film ? (
                                            <Poster
                                              key={film.filmId}
                                              posterUrl={film.filmPosterUrl || 'noposter'}
                                              style={{
                                                width: posterWidth,
                                                height: posterHeight,
                                                marginRight: i % 4 === 3 ? 0 : widescreen ? listSpacing : listSpacing/2,
                                                borderWidth: 2,
                                                borderColor: Colors.border_color,
                                                borderRadius: 6,
                                              }}
                                            />
                                          ) : (
                                            <View
                                              key={`placeholder-${i}`}
                                              style={{
                                                width: posterWidth,
                                                height: posterHeight,
                                                marginRight: i % 4 === 3 ? 0 : widescreen ? listSpacing : listSpacing/2,
                                              }}
                                            />
                                          )
                                        ))
                                      }
                                    </View>
                                    <HText style={[styles.description, {fontSize: widescreen ? 16 : 14}]}>
                                      {format.sliceText((item.description || '').replace(/\n{2,}/g, '\n'), widescreen ? 500 : 150)}
                                    </HText>
                                    <View style={styles.statsRow}>
                                      <List height={widescreen ? 20 : 16} width={widescreen ? 20 : 16} />
                                      <HText style={[styles.statText, {color: Colors._heteroboxd, fontSize: widescreen ? 16 : 12}]}>{format.formatCount(item.listEntryCount)} </HText>
                                      <Heart height={widescreen ? 16 : 12} width={widescreen ? 16 : 12} fill={Colors.heteroboxd} />
                                      <HText style={[styles.statText, {fontSize: widescreen ? 16 : 12}]}>{format.formatCount(item.likeCount)}</HText>
                                    </View>
                                  </Pressable>
                                </View>
                              ))}
                            </View>
                          </View>
                        </>
                      )}
                    </>
                  )}
                </>
              )}
            </>
          ) : (
            <Link href='/login' style={{marginVertical: 50, textAlign: 'center', color: Colors.text, fontWeight: 'bold', fontSize: widescreen ? 24 : 18}}><HText style={{color: Colors.heteroboxd}}>SIGN IN</HText> or <HText style={{color: Colors._heteroboxd}}>JOIN</HText> Heteroboxd for <HText style={{color: Colors.text_title}}>FREE</HText> to track and rate films, write reviews, create lists, interact with other users, and access other members-only features!</Link>
          )
        }

        <HText style={{marginTop: widescreen ? 250 : 100, marginBottom: insets.bottom, color: Colors.text, fontSize: widescreen ? 18 : 14, textAlign: 'center'}}>Heteroboxd uses <Link style={{color: Colors.heteroboxd}} href='https://developer.themoviedb.org/docs/getting-started'>TMDB's API</Link> for film data, bearing no endorsement whatsoever.</HText>
      </ScrollView>

      <SlidingMenu
        menuShown={menuShown2}
        closeMenu={closeMenu2}
        translateY={translateY2}
        widescreen={widescreen}
        width={width}
      >
        <Interact
          widescreen={widescreen}
          filmId={selected}
          close={closeMenu2}
          fade={() => {}}
          del={() => {}}
        />
      </SlidingMenu>
      {
        widescreen && showLb && (
          <View style={{position: 'absolute', paddingHorizontal: 15, bottom: 60, left: 20, backgroundColor: Colors.card, borderRadius: 5, borderWidth: 2, borderColor: Colors._heteroboxd, flexDirection: 'row', alignItems: 'center', justifyContent: 'center'}}>
            <Pressable style={{paddingVertical: 25}} onPress={() => Linking.openURL('https://www.heteroboxd.com/import/data')}>
              <HText style={{textAlign: 'center', fontWeight: '600', color: Colors.text_title, fontSize: 20}}>
                <HText style={{color: '#ffffff'}}>Migrating from </HText><HText style={{color: '#ff8000'}}>Let</HText><HText style={{color: '#00e054'}}>ter</HText><HText style={{color: '#40bcf4'}}>boxd</HText>? Import all of your data in one click!
              </HText>
            </Pressable>
            <Pressable style={{marginLeft: 10}} onPress={() => setShowLb(false)}>
              <X width={24} height={24} />
            </Pressable>
          </View>
        )
      }
    </View>
    </>
  )
}

const wrappedStyles = StyleSheet.create({
  overlay: { flex: 1, backgroundColor: 'rgba(0,0,0,0.6)', justifyContent: 'center', alignItems: 'center' },
  card: { backgroundColor: Colors.card, borderRadius: 16, padding: 24, width: '80%', maxWidth: 400, alignItems: 'center' },
  title: { color: Colors.text_title, fontSize: 20, fontFamily: 'Inter_400Regular', marginBottom: 12, textAlign: 'center' },
  body: { color: Colors.text, fontSize: 14, textAlign: 'center', marginBottom: 24 },
  button: { backgroundColor: Colors._heteroboxd, borderRadius: 10, paddingVertical: 12, paddingHorizontal: 32 },
  buttonText: { color: Colors.text_button, fontSize: 16, fontFamily: 'Inter_400Regular' },
  dismiss: { marginTop: 16 },
  dismissText: { color: Colors.text, fontSize: 14 },
})

export default Home

const styles = StyleSheet.create({
  badge: {
    position: 'absolute',
    top: -3,
    right: -3,
    width: 10,
    height: 10,
    borderRadius: 5,
    backgroundColor: 'red',
  },
  regionalTitle: {
    fontWeight: "500",
    fontSize: 20,
    color: Colors.text_title,
    textAlign: "left",
  },
  card: {
    borderTopWidth: 1,
    borderBottomWidth: 1,
    borderColor: Colors.border_color,
    borderRadius: 6,
    backgroundColor: Colors.card,
    padding: 5
  },
  statsRow: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'center',
    marginVertical: 3,
  },
  statText: {
    marginHorizontal: 4,
    fontWeight: 'bold',
    color: Colors.heteroboxd,
  },
  listTitle: {
    color: Colors.text_title,
    fontWeight: '500',
    padding: 10,
  },
  description: {
    color: Colors.text,
    padding: 10,
  },
  text: {
    fontWeight: "350",
    marginTop: 5,
    marginBottom: 0,
    fontSize: 16,
    color: Colors.text,
    textAlign: "center",
  }
})
